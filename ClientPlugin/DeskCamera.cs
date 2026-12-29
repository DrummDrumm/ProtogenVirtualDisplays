using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using Sandbox.Game.Entities;
using Sandbox.Game.World;
using Sandbox.Graphics;
using Sandbox.ModAPI;
using SharpDX.DXGI;
using VRage.Generics;
using VRage.Render.Scene;
using VRage.Render11.Common;
using VRage.Render11.LightingStage.EnvironmentProbe;
using VRage.Render11.Render;
using VRage.Render11.Resources;
using VRage.Render11.Resources.Internal;
using VRageMath;
using VRageRender;
using VRageRender.Messages;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Live camera feeds on the virtual desk's screens: a camera block on your ship, or your connector's dock camera view.
///
/// Why this works where an offscreen texture didn't: the game renders its 3D scene once a frame, for the main camera only.
/// A texture or billboard material we make is never filled with a scene, because nothing renders one into it. So, as Target
/// View does for its picture-in-picture, we drive the game's own scene render a second time ourselves: on the render thread,
/// straight after the main scene (a postfix on MyRender11.DrawGameScene), the camera matrices and resolution are swapped to the
/// feed's camera, the game's untouched DrawGameScene runs into a texture of ours (a Harmony reverse patch, so no other plugin's
/// patches run inside it), everything is put back, and the picture is stretched into the virtual screen's rect on the frame
/// itself. The HUD's sprites are drawn after the scene, so the screen's frame and labels still go on top.
///
/// Cost: one extra scene render per feed picture, so the feeds render at CamFps (default 20 a second, one feed per frame,
/// oldest first) at a capped size, without flares, SSAO, bloom, shadow-map updates, environment-probe updates, offscreen LCD
/// rendering or LOD changes; the last picture is stretched onto the screen every frame, so it stays put as your head turns.
/// All on this PC: nothing is sent, and it shows only blocks your own client already has.
/// </summary>
internal static class DeskCamera
{
    public const string Prefix = "cam.", DockKey = "cam.dock";
    /// <summary>A camera group's screen: "camg." + the group's name, escaped (the desk's saved setting uses spaces, ':' and ',').</summary>
    public const string GroupPrefix = "camg.";
    /// <summary>The feed's picture heights (4:3 widths): a few sizes, so the renderer's texture pools don't churn as screens resize.</summary>
    private static readonly int[] Heights = { 180, 270, 360, 450, 540, 720 };

    /// <summary>Any camera feed app: a camera block, a camera group or the dock camera.</summary>
    public static bool IsCamera(string key) => key != null && (key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) || IsGroup(key));

    public static bool IsGroup(string key) => key != null && key.StartsWith(GroupPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>The camera groups app: one screen for all the groups, with a hotbar. (A group really named "*" is escaped, so no clash.)</summary>
    public const string HubKey = GroupPrefix + "*";
    public static bool IsHub(string key) => HubKey.Equals(key, StringComparison.OrdinalIgnoreCase);

    public static string GroupKey(string group) => GroupPrefix + Uri.EscapeDataString(group ?? "");

    public static string GroupName(string key)
    {
        if (!IsGroup(key)) return "";
        try { return Uri.UnescapeDataString(key.Substring(GroupPrefix.Length)); } catch { return key.Substring(GroupPrefix.Length); }
    }

    /// <summary>The camera block for "cam.&lt;entityId&gt;", or null.</summary>
    public static MyCameraBlock Block(string key)
    {
        if (key == null || !key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) || key.Equals(DockKey, StringComparison.OrdinalIgnoreCase)) return null;
        return long.TryParse(key.Substring(Prefix.Length), out long id) && MyEntities.TryGetEntityById(id, out MyCameraBlock c) && !c.Closed ? c : null;
    }

    /// <summary>The cameras a seat's virtual screens can show: those on its ship (and anything locked to it by rotors, pistons or connectors) you may use.</summary>
    public static List<MyCameraBlock> Cameras(MyCubeGrid grid)
    {
        var list = new List<MyCameraBlock>();
        if (grid == null) return list;
        try
        {
            foreach (var g in MyCubeGridGroups.Static.Logical.GetGroup(grid)?.Nodes.Select(n => n.NodeData) ?? new[] { grid })
                foreach (var c in g.GetFatBlocks().OfType<MyCameraBlock>())
                    if (!c.Closed && c.HasLocalPlayerAccess()) list.Add(c);
        }
        catch (Exception e) { Plugin.Log.Throttled("desk camera list failed: " + e.Message); }
        list.Sort((a, b) => string.Compare(a.CustomName?.ToString(), b.CustomName?.ToString(), StringComparison.OrdinalIgnoreCase));
        return list;
    }

    // ------------------------------------------------------------------ camera groups

    internal static readonly Dictionary<string, (double At, List<MyCameraBlock> Cameras)> groupCache = new Dictionary<string, (double, List<MyCameraBlock>)>();
    /// <summary>The camera each group screen shows, per seat and screen (this session only).</summary>
    private static readonly Dictionary<(long Seat, int Slot, string Group), long> selected = new Dictionary<(long, int, string), long>();
    /// <summary>The group each camera groups screen is on.</summary>
    private static readonly Dictionary<(long Seat, int Slot), string> hubGroup = new Dictionary<(long, int), string>();
    private static readonly Dictionary<long, (double At, List<string> Names)> namesCache = new Dictionary<long, (double, List<string>)>();

    /// <summary>The ship's camera groups by name (looked up about once a second).</summary>
    public static List<string> GroupNames(MyCubeGrid grid)
    {
        if (grid == null) return new List<string>();
        double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        if (namesCache.TryGetValue(grid.EntityId, out var hit) && now - hit.At < 1) return hit.Names;
        var names = Groups(grid).Select(g => g.Name).ToList();
        if (namesCache.Count > 32) namesCache.Clear();
        namesCache[grid.EntityId] = (now, names);
        return names;
    }

    /// <summary>The group a screen shows: the group app's own, or the one the camera groups app is on ("" = none aboard).</summary>
    public static string GroupOf(MyCockpit seat, int slot, string key)
    {
        if (!IsHub(key)) return GroupName(key);
        var names = GroupNames(seat?.CubeGrid);
        if (names.Count == 0) return "";
        if (hubGroup.TryGetValue((seat.EntityId, slot), out var name) && names.Contains(name, StringComparer.OrdinalIgnoreCase)) return name;
        return names[0];
    }

    /// <summary>The terminal groups on this ship (as the seat's terminal sees them) with at least one camera, by name.</summary>
    public static List<(string Name, int Count)> Groups(MyCubeGrid grid)
    {
        var list = new List<(string, int)>();
        try
        {
            var gts = grid == null ? null : MyAPIGateway.TerminalActionsHelper?.GetTerminalSystemForGrid(grid);
            if (gts == null) return list;
            var groups = new List<Sandbox.ModAPI.Ingame.IMyBlockGroup>();
            var cams = new List<Sandbox.ModAPI.Ingame.IMyCameraBlock>();
            gts.GetBlockGroups(groups);
            foreach (var g in groups)
            {
                cams.Clear();
                g.GetBlocksOfType(cams);
                if (cams.Count > 0) list.Add((g.Name, cams.Count));
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("desk camera group list failed: " + e.Message); }
        list.Sort((a, b) => string.Compare(a.Item1, b.Item1, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    /// <summary>A group's cameras you may use, in name order (looked up about once a second).</summary>
    public static List<MyCameraBlock> GroupCameras(MyCubeGrid grid, string group)
    {
        if (grid == null) return new List<MyCameraBlock>();
        string id = grid.EntityId + "|" + group.ToLowerInvariant();
        double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        if (groupCache.TryGetValue(id, out var hit) && now - hit.At < 1) return hit.Cameras;
        var list = new List<MyCameraBlock>();
        try
        {
            var gts = MyAPIGateway.TerminalActionsHelper?.GetTerminalSystemForGrid(grid);
            var groups = new List<Sandbox.ModAPI.Ingame.IMyBlockGroup>();
            gts?.GetBlockGroups(groups, g => g.Name.Equals(group, StringComparison.OrdinalIgnoreCase));
            var cams = new List<Sandbox.ModAPI.Ingame.IMyCameraBlock>();
            foreach (var g in groups) g.GetBlocksOfType(cams);
            foreach (var c in cams.OfType<MyCameraBlock>().Distinct())
                if (!c.Closed && c.HasLocalPlayerAccess()) list.Add(c);
            list.Sort((a, b) => string.Compare(a.CustomName?.ToString(), b.CustomName?.ToString(), StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) { Plugin.Log.Throttled("desk camera group lookup failed: " + e.Message); }
        if (groupCache.Count > 64) groupCache.Clear();
        groupCache[id] = (now, list);
        return list;
    }

    /// <summary>The camera a group screen shows now (the one picked, else the group's first), its place and the group's size.</summary>
    public static (MyCameraBlock Camera, int Index, int Count) Current(MyCockpit seat, int slot, string key)
    {
        string group = GroupOf(seat, slot, key);
        var cams = group.Length == 0 ? null : GroupCameras(seat?.CubeGrid, group);
        if (cams == null || cams.Count == 0) return (null, -1, 0);
        int i = selected.TryGetValue((seat.EntityId, slot, group.ToLowerInvariant()), out long id) ? cams.FindIndex(c => c.EntityId == id) : -1;
        if (i < 0) i = 0;
        return (cams[i], i, cams.Count);
    }

    /// <summary>The toolbar's next / previous camera: every camera group screen of the seat you're in steps through its group.</summary>
    public static string Cycle(int step)
    {
        var seat = Desk.Seat();
        if (seat == null) return "Sit in a cockpit first.";
        var desk = Desk.DeskFor(seat);
        var said = new List<string>();
        for (int s = 0; s < desk.Count && s < desk.Apps.Count; s++)
        {
            string key = desk.Apps[s];
            if (!IsGroup(key)) continue;
            string group = GroupOf(seat, s, key);
            var (cam, i, n) = Current(seat, s, key);
            if (cam == null) { said.Add("screen " + (s + 1) + ": " + (group.Length > 0 ? "no cameras in " + group : "no camera groups")); continue; }
            int next = ((i + step) % n + n) % n;
            var cams = GroupCameras(seat.CubeGrid, group);
            selected[(seat.EntityId, s, group.ToLowerInvariant())] = cams[next].EntityId;
            said.Add(group + " " + (next + 1) + "/" + n + ": " + cams[next].CustomName);
        }
        if (said.Count == 0) return "No virtual screen in this seat shows a camera group (pick CAM - Camera groups in its terminal).";
        if (!Desk.Open) said.Add("(virtual screens are off)");
        return string.Join("; ", said);
    }

    /// <summary>The toolbar's next / previous camera group: the camera groups screens of the seat you're in move along their hotbar.</summary>
    public static string CycleGroup(int step)
    {
        var seat = Desk.Seat();
        if (seat == null) return "Sit in a cockpit first.";
        var desk = Desk.DeskFor(seat);
        var names = GroupNames(seat.CubeGrid);
        var said = new List<string>();
        for (int s = 0; s < desk.Count && s < desk.Apps.Count; s++)
        {
            if (!IsHub(desk.Apps[s])) continue;
            if (names.Count == 0) return "This ship has no camera groups.";
            string group = GroupOf(seat, s, HubKey);
            int i = Math.Max(0, names.FindIndex(x => x.Equals(group, StringComparison.OrdinalIgnoreCase)));
            int next = ((i + step) % names.Count + names.Count) % names.Count;
            hubGroup[(seat.EntityId, s)] = names[next];
            said.Add("Camera group " + (next + 1) + "/" + names.Count + ": " + names[next]);
        }
        if (said.Count == 0) return "No virtual screen in this seat shows CAM - Camera groups (pick it in the seat's terminal).";
        if (!Desk.Open) said.Add("(virtual screens are off)");
        return string.Join("; ", said);
    }

    /// <summary>A click on the hotbar: that group.</summary>
    public static void PickGroup(MyCockpit seat, int slot, int index)
    {
        var names = GroupNames(seat?.CubeGrid);
        if (index >= 0 && index < names.Count) hubGroup[(seat.EntityId, slot)] = names[index];
    }

    public static void StepGroup(MyCockpit seat, int slot, int step)
    {
        var names = GroupNames(seat?.CubeGrid);
        if (names.Count == 0) return;
        string group = GroupOf(seat, slot, HubKey);
        int i = Math.Max(0, names.FindIndex(x => x.Equals(group, StringComparison.OrdinalIgnoreCase)));
        PickGroup(seat, slot, ((i + step) % names.Count + names.Count) % names.Count);
    }

    /// <summary>A click on a pip: that camera of the screen's group.</summary>
    public static void PickCamera(MyCockpit seat, int slot, string key, int index)
    {
        string group = GroupOf(seat, slot, key);
        if (group.Length == 0) return;
        var cams = GroupCameras(seat.CubeGrid, group);
        if (index >= 0 && index < cams.Count) selected[(seat.EntityId, slot, group.ToLowerInvariant())] = cams[index].EntityId;
    }

    public static void StepCamera(MyCockpit seat, int slot, string key, int step)
    {
        var (cam, i, n) = Current(seat, slot, key);
        if (cam != null) PickCamera(seat, slot, key, ((i + step) % n + n) % n);
    }

    /// <summary>A camera's own toolbar action: shown on this seat's camera group screens whose group has it.</summary>
    public static string Select(MyCameraBlock camera)
    {
        var seat = Desk.Seat();
        if (seat == null || camera == null) return "Sit in a cockpit first.";
        var desk = Desk.DeskFor(seat);
        int shown = 0;
        bool Has(string group) => group.Length > 0 && GroupCameras(seat.CubeGrid, group).Any(c => c.EntityId == camera.EntityId);
        for (int s = 0; s < desk.Count && s < desk.Apps.Count; s++)
        {
            string key = desk.Apps[s];
            if (!IsGroup(key)) continue;
            string group = GroupOf(seat, s, key);
            if (!Has(group))
            {
                // the camera groups app moves to a group that has it
                group = IsHub(key) ? GroupNames(seat.CubeGrid).FirstOrDefault(Has) : null;
                if (group == null) continue;
                hubGroup[(seat.EntityId, s)] = group;
            }
            selected[(seat.EntityId, s, group.ToLowerInvariant())] = camera.EntityId;
            shown++;
        }
        return shown > 0 ? camera.CustomName + " on " + (shown == 1 ? "its virtual screen" : shown + " virtual screens")
                         : camera.CustomName + " isn't in a camera group shown on this seat's virtual screens.";
    }

    /// <summary>The words over a group screen's picture: "GROUP 2/4: CAMERA".</summary>
    public static string GroupCaption(MyCockpit seat, int slot, string key)
    {
        var (cam, i, n) = Current(seat, slot, key);
        string group = GroupOf(seat, slot, key);
        if (group.Length == 0) return "CAMERA GROUPS";
        return (group + (cam != null ? " " + (i + 1) + "/" + n + ": " + cam.CustomName : "")).ToUpperInvariant();
    }

    public static string Label(string key)
    {
        if (IsHub(key)) return "CAM - Camera groups";
        if (IsGroup(key)) return "CAM - Group: " + GroupName(key);
        if (key.Equals(DockKey, StringComparison.OrdinalIgnoreCase)) return "CAM - Dock camera (connector view)";
        var c = Block(key);
        return "CAM - Camera: " + (c != null ? c.CustomName?.ToString() : "(gone) " + key.Substring(Prefix.Length));
    }

    // ------------------------------------------------------------------ the game thread: what to show where

    private struct Request
    {
        public int Slot;
        public string Key;
        public uint Actor;           // the camera's grid's render object
        public MatrixD Local;        // the camera's matrix relative to that grid
        public float Fov, Near, Far, FarFar;
        public RectangleF Rect;      // on the display, in pixels
        public Vector2 Screen;       // the display's size, in the same pixels
        public bool Panel;           // shown on a panel fixed in the cockpit, not stretched onto the display
    }

    private static readonly List<Request> pending = new List<Request>();
    private static Request[] requests = Array.Empty<Request>();

    /// <summary>Start of the virtual desk's draw.</summary>
    public static void Begin() => pending.Clear();

    /// <summary>End of the virtual desk's draw: the feeds the render thread draws from the next scene on.</summary>
    public static void End()
    {
        ticksWithoutDraw = 0;
        if (pending.Count == 0) { if (requests.Length != 0) Volatile.Write(ref requests, Array.Empty<Request>()); return; }
        Volatile.Write(ref requests, pending.ToArray());
    }

    /// <summary>No feeds (the desk isn't drawn this frame: the full-screen dock camera, HUD hidden...).</summary>
    public static void Clear()
    {
        TargetViewLink.Place(null);   // the screens aren't drawn: Target View's picture is back on the HUD
        pending.Clear();
        if (requests.Length != 0) Volatile.Write(ref requests, Array.Empty<Request>());
    }

    private static int ticksWithoutDraw;

    /// <summary>
    /// Every update: if the desk hasn't been drawn for two ticks (some path skipped it), the feeds stop, so a picture is
    /// never left on screen without its virtual screen.
    /// </summary>
    public static void Tick()
    {
        if (++ticksWithoutDraw >= 2) Clear();
    }

    /// <summary>
    /// A camera screen, drawn at <paramref name="rect"/> (display pixels) this frame. Returns null when its feed will show,
    /// else why not (drawn on the screen instead).
    /// </summary>
    /// <param name="fovY">The dock camera's vertical field of view (radians), to line up with an overlay's lens; 0 = the main view's.</param>
    public static string Show(int slot, MyCockpit seat, string key, RectangleF rect, float fovY = 0, bool panel = false)
    {
        if (!patched) return failed ?? "Camera feeds unavailable (see the log)";
        var cam = MySector.MainCamera;
        if (cam == null || rect.Width < 24 || rect.Height < 18) return "";
        MatrixD world;
        MyCubeGrid grid;
        float fov = cam.FieldOfView;
        if (key.Equals(DockKey, StringComparison.OrdinalIgnoreCase))
        {
            // where the dock camera sits: the Docking Solutions plugin's (your connector's face, looking out)
            if (!DockingLink.Ready) return DockingLink.NotLoaded;
            var f = DockingLink.Api.CameraFrame(seat);
            if (!f.Item1) return "No free connector on this ship";
            world = f.Item2;
            grid = f.Item3 as MyCubeGrid;
            if (grid == null) return "No connector";
            if (fovY > 0) fov = fovY;
        }
        else
        {
            var c = Block(key);
            if (IsGroup(key))
            {
                c = Current(seat, slot, key).Camera;
                if (c == null) return GroupOf(seat, slot, key) is var g && g.Length > 0 ? "No cameras in group " + g : "No camera groups on this ship";
                key = Prefix + c.EntityId;   // the feed is that camera's (a new camera renders at once)
            }
            if (c == null) return "Camera not found";
            if (!c.HasLocalPlayerAccess()) return "No access to " + c.CustomName;
            if (!c.IsWorking) return c.CustomName + " is off";
            world = View(seat, c);
            grid = c.CubeGrid;
            fov = CameraFov(c);
        }
        uint actor = grid?.Render?.GetRenderObjectID() ?? uint.MaxValue;
        if (actor == uint.MaxValue) return "";
        var full = MyGuiManager.GetFullscreenRectangle();
        pending.Add(new Request
        {
            Slot = slot, Key = key, Actor = actor,
            Local = world * MatrixD.Invert(grid.WorldMatrix),
            Fov = fov, Near = cam.NearPlaneDistance, Far = cam.FarPlaneDistance, FarFar = cam.FarFarPlaneDistance,
            Rect = new RectangleF(rect.X - full.X, rect.Y - full.Y, rect.Width, rect.Height),
            Screen = new Vector2(full.Width, full.Height),
            Panel = panel,
        });
        return null;
    }

    /// <summary>
    /// The camera a camera block's picture is rendered with on this seat's screens: the block's own view, rolled (unless
    /// switched off) so that the seat's up is up in the picture, however the block is mounted.
    /// </summary>
    public static MatrixD View(MyCockpit seat, MyCameraBlock c)
    {
        MatrixD world = MatrixD.Invert(c.GetViewMatrix());
        return seat != null && VdConfig.Current.Upright ? Upright(world, seat.WorldMatrix) : world;
    }

    /// <summary>
    /// <paramref name="camera"/> rolled about its own line of sight, so it's upright to the seat. A camera looking straight
    /// up or down has no "up" of the seat's to show: the picture's top is then where yours would be if you tipped your head
    /// that way (behind you looking up, ahead looking down).
    /// </summary>
    private static MatrixD Upright(MatrixD camera, MatrixD seat)
    {
        Vector3D fwd = camera.Forward;
        Vector3D up = seat.Up - fwd * Vector3D.Dot(seat.Up, fwd);
        if (up.LengthSquared() < 0.01)
        {
            Vector3D other = Vector3D.Dot(seat.Up, fwd) > 0 ? seat.Backward : seat.Forward;
            up = other - fwd * Vector3D.Dot(other, fwd);
        }
        return up.LengthSquared() < 1e-8 ? camera : MatrixD.CreateWorld(camera.Translation, fwd, Vector3D.Normalize(up));
    }

    private static FieldInfo fovField;

    /// <summary>A camera block's field of view now (its zoom), in degrees.</summary>
    public static float FovDegrees(MyCameraBlock c) => MathHelper.ToDegrees(CameraFov(c));

    /// <summary>Wheel notches each camera is zoomed by on the virtual screens (until you leave the game); the block isn't changed.</summary>
    private static readonly Dictionary<long, int> zoom = new Dictionary<long, int>();

    /// <summary>The mouse wheel over a camera's screen: notches in (positive) or out.</summary>
    public static void Zoom(MyCockpit seat, int slot, string key, int notches)
    {
        var c = IsGroup(key) ? Current(seat, slot, key).Camera : Block(key);
        if (c == null) return;
        zoom.TryGetValue(c.EntityId, out int n);
        // at the lens's limit, further notches aren't counted, so the first one back answers
        if (Math.Abs(Zoomed(c, n + notches) - Zoomed(c, n)) > 1e-4f) zoom[c.EntityId] = n + notches;
    }

    /// <summary>The field of view a camera is shown with: its own zoom, then the wheel's.</summary>
    private static float CameraFov(MyCameraBlock c) => Zoomed(c, zoom.TryGetValue(c.EntityId, out int n) ? n : 0);

    private static float Zoomed(MyCameraBlock c, int notches)
    {
        var def = c.BlockDefinition;
        float fov = def?.MaxFov ?? MathHelper.ToRadians(60);
        try
        {
            fovField ??= AccessTools.Field(typeof(MyCameraBlock), "m_fov");
            if (fovField?.GetValue(c) is float f && f > 0.001f) fov = f;
        }
        catch { }
        if (def != null) fov = MathHelper.Clamp(fov, def.MinFov, def.MaxFov);
        fov *= (float)Math.Pow(0.85, notches);
        if (def != null) fov = MathHelper.Clamp(fov, def.MinFov, def.MaxFov);
        return MathHelper.Clamp(fov, MathHelper.ToRadians(5), MathHelper.ToRadians(120));
    }

    // ------------------------------------------------------------------ hooking the renderer

    private static readonly Harmony harmony = new Harmony("ProtogenVirtualDisplays.DeskCamera");
    private static bool patched;
    private static string failed;

    /// <summary>Called once from Plugin.Init (before the first frame, so no patch lands while the renderer runs).</summary>
    public static void Init()
    {
        if (patched) return;
        try
        {
            var draw = AccessTools.Method(typeof(MyRender11), "DrawGameScene");
            if (draw == null) throw new MissingMethodException("MyRender11.DrawGameScene");
            harmony.CreateReversePatcher(draw, new HarmonyMethod(typeof(DeskCamera), nameof(DrawGameSceneOriginal))).Patch();
            harmony.Patch(draw, postfix: new HarmonyMethod(typeof(DeskCamera), nameof(DrawGameScenePostfix)));
            var skip = new HarmonyMethod(typeof(DeskCamera), nameof(SkipWhileFeed));
            foreach (var m in new[]
                     {
                         AccessTools.Method(typeof(MyEnvironmentProbe), nameof(MyEnvironmentProbe.UpdateProbe)),
                         AccessTools.Method(typeof(MyEnvironmentProbe), nameof(MyEnvironmentProbe.UpdateCullQuery)),
                         AccessTools.Method(typeof(MyEnvironmentProbe), nameof(MyEnvironmentProbe.FinalizeEnvProbes)),
                         AccessTools.Method(typeof(MyOffscreenRenderer), nameof(MyOffscreenRenderer.Render)),
                         AccessTools.Method(typeof(MyHighlight), nameof(MyHighlight.CopyDepthStencil)),
                         AccessTools.Method(typeof(MyHighlight), nameof(MyHighlight.Run)),
                         AccessTools.Method(typeof(MyShadowCascades), nameof(MyShadowCascades.Gather),
                             new[] { typeof(VRage.Render11.RenderContext.MyRenderContext), typeof(MyCommon.MyScreenLayout).MakeByRefType(), typeof(ISrvBindable), typeof(int) }),
                     })
            {
                if (m == null) { Plugin.Log.Write("desk camera: a renderer method to skip wasn't found (feeds may cost more)"); continue; }
                harmony.Patch(m, prefix: skip);
            }
            var prepare = AccessTools.Method(typeof(MyShadowCascades), nameof(MyShadowCascades.PrepareQueries));
            if (prepare != null) harmony.Patch(prepare, prefix: new HarmonyMethod(typeof(DeskCamera), nameof(PrepareQueriesPrefix)));
            var depth = AccessTools.Method(typeof(MyDepthStencilManager), nameof(MyDepthStencilManager.CreateDepthStencil));
            if (depth != null) harmony.Patch(depth, transpiler: new HarmonyMethod(typeof(DeskCamera), nameof(DepthStencilTranspiler)));
            patched = true;
            Plugin.Log.Write("Virtual screen camera feeds ready.");
        }
        catch (Exception e)
        {
            failed = "Camera feeds unavailable: " + e.GetType().Name;
            Plugin.Log.Write("desk camera: hooking the renderer failed, camera screens will say so: " + e);
            try { harmony.UnpatchAll(harmony.Id); } catch { }
        }
    }

    public static void Dispose()
    {
        try { harmony.UnpatchAll(harmony.Id); } catch { }
        patched = false;
    }

    /// <summary>The game's own DrawGameScene, without anyone's patches (filled in by the reverse patch).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DrawGameSceneOriginal(IRtvBindable renderTarget, out IBorrowedRtvTexture debugAmbientOcclusion) =>
        throw new NotImplementedException("reverse patch not applied");

    /// <summary>True while a feed's scene is being rendered.</summary>
    public static bool Drawing { get; private set; }

    private static bool SkipWhileFeed() => !Drawing;

    /// <summary>Feeds reuse this frame's shadow maps: only the cascades' constants are refreshed for the feed's camera.</summary>
    private static bool PrepareQueriesPrefix(MyShadowCascades __instance, VRage.Render11.RenderContext.MyRenderContext rc)
    {
        if (!Drawing || !__instance.Enabled) return true;
        __instance.m_cascadeStats.Update();
        __instance.FillConstantBuffer(rc, __instance.m_csmConstants2);
        __instance.FillConstantBuffer(rc, __instance.m_csmConstants);
        return false;
    }

    /// <summary>
    /// The depth-stencil pool returns null (and the game throws) once its first 16 objects are used; a feed's size needs its
    /// own depth buffers, so it's allowed to grow like the other pools.
    /// </summary>
    private static IEnumerable<CodeInstruction> DepthStencilTranspiler(IEnumerable<CodeInstruction> code)
    {
        var allocate = AccessTools.Method(typeof(MyObjectsPool<MyDepthStencil>), nameof(MyObjectsPool<MyDepthStencil>.Allocate));
        var grow = AccessTools.Method(typeof(DeskCamera), nameof(AllocateDepthStencil));
        foreach (var i in code)
        {
            if ((i.opcode == OpCodes.Callvirt || i.opcode == OpCodes.Call) && Equals(i.operand, allocate)) yield return new CodeInstruction(OpCodes.Call, grow).WithLabels(i.labels);
            else yield return i;
        }
    }

    private static MyDepthStencil AllocateDepthStencil(MyObjectsPool<MyDepthStencil> pool, bool nullAllowed)
    {
        if (nullAllowed) return pool.Allocate(true);
        pool.AllocateOrCreate(out var item);
        return item;
    }

    // ------------------------------------------------------------------ the render thread

    private sealed class Feed
    {
        public IRtvTexture Texture;
        public int W, H;
        public Format Format;
        public string Key;
        public long RenderedAt;
        public bool Ready;
    }

    private static readonly Feed[] feeds = Enumerable.Range(0, Desk.AllSlots).Select(_ => new Feed()).ToArray();
    private static int idleFrames;

    private static long mainSize;

    /// <summary>
    /// The size of the main scene's picture (zero before the first one, or without the renderer hooked). For the main thread:
    /// the renderer's own resolution is changed for a moment by every camera render (feeds, Target View).
    /// </summary>
    public static Vector2I MainSize
    {
        get
        {
            long v = Interlocked.Read(ref mainSize);
            return new Vector2I((int)(v >> 32), (int)v);
        }
    }

    /// <summary>After the main scene: render the feed that's most due, then stretch every feed's picture onto its screen.</summary>
    private static void DrawGameScenePostfix(IRtvBindable renderTarget)
    {
        if (Drawing || renderTarget == null) return;
        SpriteRedirect.Sweep();
        var main = TrueSize(renderTarget);
        Interlocked.Exchange(ref mainSize, (long)main.X << 32 | (uint)main.Y);
        var reqs = Volatile.Read(ref requests);
        if (reqs.Length == 0)
        {
            // nothing on show for a while (left the seat, desk off): give the textures back
            if (++idleFrames == 300) Free();
            return;
        }
        idleFrames = 0;
        try
        {
            var size = main;
            if (size.X < 64 || size.Y < 64) return;
            var format = renderTarget.Rtv.Description.Format;
            long now = Stopwatch.GetTimestamp();
            long every = Stopwatch.Frequency / Math.Max(1, Math.Min(60, VdConfig.Current.CamFps));
            // the most overdue feed (or one never drawn, or resized) gets this frame's render
            int pick = -1;
            long oldest = long.MaxValue;
            for (int i = 0; i < reqs.Length; i++)
            {
                var r = reqs[i];
                if (r.Slot < 0 || r.Slot >= feeds.Length) continue;
                var f = feeds[r.Slot];
                var (w, h) = PictureSize(r, size);
                bool stale = !f.Ready || f.Key != r.Key || f.W != w || f.H != h || f.Format != format;
                long at = stale ? long.MinValue : f.RenderedAt;
                if (!stale && now - at < every) continue;
                if (at < oldest) { oldest = at; pick = i; }
            }
            if (pick >= 0) Render(reqs[pick], format, size, now);
            // every frame: each ready picture onto its screen, where the screen is now
            for (int i = 0; i < reqs.Length; i++)
            {
                var r = reqs[i];
                if (r.Slot < 0 || r.Slot >= feeds.Length) continue;
                var f = feeds[r.Slot];
                if (!f.Ready || f.Texture == null || f.Key != r.Key) continue;
                if (r.Panel) { ToPanel(r.Slot, f); continue; }
                float sx = size.X / Math.Max(1f, r.Screen.X), sy = size.Y / Math.Max(1f, r.Screen.Y);
                var vp = new MyViewport(r.Rect.X * sx, r.Rect.Y * sy, r.Rect.Width * sx, r.Rect.Height * sy);
                Stretch(renderTarget, f.Texture, vp);
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("desk camera feed failed: " + e.Message); }
    }

    private static readonly Feed targetShot = new Feed();

    /// <summary>
    /// Render thread: Target View's picture (the top-left w x h of its texture) onto these screens' panels (a bit per slot).
    /// </summary>
    public static bool TargetPicture(IRtvTexture source, int w, int h, int slots)
    {
        if (w < 8 || h < 8 || w > source.Size.X || h > source.Size.Y) return false;
        var format = source.Rtv.Description.Format;
        var f = targetShot;
        if (f.Texture == null || f.W != w || f.H != h || f.Format != format)
        {
            if (f.Texture != null) MyManagers.RwTextures.DisposeTex(ref f.Texture);
            f.Texture = MyManagers.RwTextures.CreateRtv("ProtogenVirtualDisplays.TargetShot", w, h, format);
            f.W = w; f.H = h; f.Format = format;
        }
        var region = new SharpDX.Direct3D11.ResourceRegion { Left = 0, Top = 0, Front = 0, Right = w, Bottom = h, Back = 1 };
        MyRender11.RC.CopySubresourceRegion(source, 0, region, f.Texture, 0, 0, 0, 0);
        for (int i = 0; i < Desk.Slots; i++)
            if ((slots & 1 << i) != 0) ToPanel(i, f);
        idleFrames = 0;
        return true;
    }

    /// <summary>Render thread: Target View drew nothing, so these screens' panels have no picture.</summary>
    public static void NoTargetPicture(int slots)
    {
        for (int i = 0; i < Desk.Slots; i++)
            if ((slots & 1 << i) != 0) panelReady[i] = false;
    }

    /// <summary>
    /// A panel's camera picture (render thread). The scene render's alpha isn't a coverage (the anti-aliasing keeps the
    /// brightness there), so the picture is copied into a texture of its own cleared opaque, colours only; the panel's
    /// billboard renderer then shows it behind the screen's frame and overlay.
    /// </summary>
    private static void ToPanel(int slot, Feed f)
    {
        ref var p = ref panelPics[slot];
        if (p == null || p.Size.X != f.W || p.Size.Y != f.H || p.Format != f.Format)
        {
            if (p != null) MyManagers.RwTextures.DisposeTex(ref p);
            p = MyManagers.RwTextures.CreateRtv("ProtogenVirtualDisplays.PanelCam" + slot, f.W, f.H, f.Format);
        }
        var rc = MyRender11.RC;
        rc.ClearRtv(p, new SharpDX.Mathematics.Interop.RawColor4(0, 0, 0, 1));
        rc.SetBlendState(MyBlendStateManager.BlendReplaceNoAlphaChannel);
        rc.SetInputLayout(null);
        rc.PixelShader.Set(MyCopyToRT.CopyPs);
        rc.SetRtv(p);
        rc.SetDepthStencilState(MyDepthStencilStateManager.IgnoreDepthStencil);
        rc.PixelShader.SetSrv(0, f.Texture);
        MyScreenPass.DrawFullscreenQuad(rc, new MyViewport(f.W, f.H));
        rc.PixelShader.SetSrv(0, null);
        rc.SetBlendState(null);
        panelReady[slot] = true;
    }

    private static readonly IRtvTexture[] panelPics = new IRtvTexture[Desk.Slots];
    private static readonly bool[] panelReady = new bool[Desk.Slots];

    /// <summary>The camera picture last copied for a panel's screen (render thread), or null.</summary>
    public static IRtvTexture PanelPicture(int slot) => slot >= 0 && slot < panelPics.Length && panelReady[slot] ? panelPics[slot] : null;

    /// <summary>
    /// The real size of what's drawn on. The back buffer reports the scene's resolution instead of its own, which is smaller
    /// while an upscaler (DLSS) or the game's dynamic resolution is on.
    /// </summary>
    private static Vector2I TrueSize(IRtvBindable target)
    {
        if (!(target.Resource is SharpDX.Direct3D11.Texture2D t)) return target.Size;
        var d = t.Description;
        return new Vector2I(d.Width, d.Height);
    }

    /// <summary>
    /// The picture stretched into a part of the screen: what MyCopyToRT.Run does, drawn here because upscaler plugins (DLSS)
    /// take every MyCopyToRT.Run onto the back buffer for the finished frame and stretch it over the whole screen.
    /// </summary>
    private static void Stretch(IRtvBindable target, ISrvBindable picture, MyViewport vp)
    {
        var rc = MyRender11.RC;
        rc.SetBlendState(null);
        rc.SetInputLayout(null);
        rc.PixelShader.SetSamplers(0, MySamplerStateManager.StandardSamplers);
        rc.PixelShader.Set(MyCopyToRT.m_stretchPs);
        rc.SetRtv(target);
        rc.SetDepthStencilState(MyDepthStencilStateManager.IgnoreDepthStencil);
        rc.PixelShader.SetSrv(0, picture);
        MyScreenPass.DrawFullscreenQuad(rc, vp);
    }

    private static (int W, int H) PictureSize(Request r, Vector2I screen)
    {
        float sy = screen.Y / Math.Max(1f, r.Screen.Y);
        float want = r.Rect.Height * sy;
        int cap = Math.Min(screen.Y, Math.Max(180, VdConfig.Current.CamRes));
        int h = Heights.FirstOrDefault(x => x >= want * 0.9f);
        if (h == 0 || h > cap) h = Math.Min(cap, Heights.Last(x => x <= cap));
        int w = (int)Math.Round(h * r.Rect.Width / Math.Max(1f, r.Rect.Height) / 2) * 2;
        return (Math.Max(32, Math.Min(screen.X, w)), Math.Max(24, h));
    }

    /// <summary>One feed's scene into its texture: the game's own scene render, from the feed's camera, at the feed's size.</summary>
    private static void Render(Request r, Format format, Vector2I screen, long now)
    {
        var f = feeds[r.Slot];
        if (!(MyIDTracker<MyActor>.FindByID(r.Actor) is MyActor actor)) return;
        // where the camera is at this frame's render (the grid's interpolated matrix), so it's not a frame behind a fast ship
        MatrixD world = r.Local * actor.WorldMatrix;
        var (w, h) = PictureSize(r, screen);
        if (f.Texture == null || f.W != w || f.H != h || f.Format != format)
        {
            if (f.Texture != null) MyManagers.RwTextures.DisposeTex(ref f.Texture);
            f.Texture = MyManagers.RwTextures.CreateRtv("ProtogenVirtualDisplays.Cam" + r.Slot, w, h, format);
            f.W = w; f.H = h; f.Format = format; f.Ready = false;
        }

        var env = MyRender11.Environment.Matrices;
        var view0 = env.ViewD;
        var proj0 = env.OriginalProjection;
        var projFar0 = env.OriginalProjectionFar;
        float fov0 = env.FovH, near0 = env.NearClipping, far0 = env.FarClipping;
        float offX = env.Projection.M31, offY = env.Projection.M32;
        var pos0 = env.CameraPosition;
        bool smooth0 = env.LastUpdateWasSmooth;
        var viewport0 = MyRender11.ViewportResolution;
        var resolution0 = MyRender11.m_resolution;
        var overrides = MyRender11.DebugOverrides;
        bool flares0 = overrides.Flares, ssao0 = overrides.SSAO, bloom0 = overrides.Bloom;
        bool frozen0 = MyRender11.Settings.ShadowCameraFrozen, postPP0 = MyRender11.Settings.DrawBillboardsPostPP;
        var geometry = MyManagers.GeometryRenderer;
        bool lod0 = geometry.IsLodUpdateEnabled;
        // the older renderer's models (cockpits, screens, many block parts) pick their LOD from whichever camera renders, and
        // start a dithered fade when it changes: a far feed camera would set them fading each time, a halo on the main view
        var lodding = MyCommon.LoddingSettings;
        bool oldLod0 = lodding != null && lodding.Global.IsUpdateEnabled;
        bool lumKept = false;
        // the eye adaptation's exposure: two 1x1 textures the scene render swaps each time (the new one first); a feed's
        // render would leave its own (dark scene) exposure as the main view's, which then re-adapts over a few frames, a
        // bright pulse each time a feed renders. The pair goes back in its order after, so the main view's stays first.
        // the frame constants' camera movement (this frame's camera minus the last one set): put back too
        var lastCamera0 = MyCommon.m_lastCameraPosition;
        var exposure = MyEyeAdaptation.m_autoExposure;
        var exposure0 = exposure != null && exposure.Length > 1 ? exposure[0] : null;
        var exposure1 = exposure0 != null ? exposure[1] : null;
        try
        {
            lumKept = SaveLuminance();
            MyRender11.ViewportResolution = new Vector2I(w, h);
            MyRender11.m_resolution = new Vector2I(w, h);
            overrides.Flares = overrides.SSAO = overrides.Bloom = false;
            MyRender11.Settings.ShadowCameraFrozen = true;
            // the cockpit's virtual screens (and their pictures) are PostPP billboards: a feed that can see them (a dock camera
            // behind the seat) would show the screen inside itself, ghosting and flickering, so a feed never draws them
            MyRender11.Settings.DrawBillboardsPostPP = false;
            geometry.IsLodUpdateEnabled = false;
            if (lodding != null) lodding.Global.IsUpdateEnabled = false;
            SetCamera(MatrixD.Invert(world), proj0, projFar0, r.Fov, r.Near, r.Far, r.FarFar, world.Translation, 0, 0, false);
            Drawing = true;
            DrawGameSceneOriginal(f.Texture, out var ao);
            ao?.Release();
            f.Ready = true;
            f.Key = r.Key;
            f.RenderedAt = now;
        }
        finally
        {
            Drawing = false;
            if (lumKept) RestoreLuminance();
            if (exposure0 != null) { exposure[0] = exposure0; exposure[1] = exposure1; }
            MyRender11.ViewportResolution = viewport0;
            MyRender11.m_resolution = resolution0;
            overrides.Flares = flares0; overrides.SSAO = ssao0; overrides.Bloom = bloom0;
            MyRender11.Settings.ShadowCameraFrozen = frozen0;
            MyRender11.Settings.DrawBillboardsPostPP = postPP0;
            geometry.IsLodUpdateEnabled = lod0;
            if (lodding != null) lodding.Global.IsUpdateEnabled = oldLod0;
            SetCamera(view0, proj0, projFar0, fov0, near0, far0, r.FarFar, pos0, offX, offY, smooth0);
            // the rest of this frame (debug draws, lines) uses the main camera's constants again
            MyCommon.m_lastCameraPosition = lastCamera0;
            MyCommon.UpdateFrameConstants();
            MyCommon.m_lastCameraPosition = lastCamera0;
        }
    }

    /// <summary>
    /// The eye adaptation's memory (the game's 1x1 average-luminance texture): every scene render updates it, so a feed's
    /// render (usually darker than the cockpit) would make the next frames of the main view over-exposed, a bright bloom
    /// round the screens that fades in a few frames, each time a feed renders. It's saved before a feed and put back after.
    /// </summary>
    private static IUavTexture lumSaved;

    private static bool SaveLuminance()
    {
        var lum = MyLuminanceAverage.m_prevLum;
        if (lum == null) return false;
        lumSaved ??= MyManagers.RwTextures.CreateUav("ProtogenVirtualDisplays.PrevLum", 1, 1, Format.R32G32_Float);
        MyRender11.RC.CopyResource(lum, lumSaved);
        return true;
    }

    private static void RestoreLuminance()
    {
        var lum = MyLuminanceAverage.m_prevLum;
        if (lum != null && lumSaved != null) MyRender11.RC.CopyResource(lumSaved, lum);
    }

    private static void SetCamera(MatrixD view, MatrixD proj, MatrixD projFar, float fov, float near, float far, float farFar, Vector3D position, float offX, float offY, bool smooth)
    {
        var msg = MyRenderProxy.MessagePool.Get<MyRenderMessageSetCameraViewMatrix>(MyRenderMessageEnum.SetCameraViewMatrix);
        try
        {
            msg.ViewMatrix = view;
            msg.ProjectionMatrix = proj;
            msg.ProjectionFarMatrix = projFar;
            msg.FOV = fov;
            msg.FOVForSkybox = fov;
            msg.NearPlane = near;
            msg.FarPlane = far;
            msg.FarFarPlane = farFar;
            msg.CameraPosition = position;
            msg.ProjectionOffsetX = offX;
            msg.ProjectionOffsetY = offY;
            msg.Smooth = smooth;
            MyRender11.SetupCameraMatrices(msg);
        }
        finally { msg.Dispose(); }
    }

    private static void Free()
    {
        try
        {
            foreach (var f in feeds)
            {
                if (f.Texture != null) MyManagers.RwTextures.DisposeTex(ref f.Texture);
                f.Ready = false; f.Key = null;
            }
            if (targetShot.Texture != null) MyManagers.RwTextures.DisposeTex(ref targetShot.Texture);
            for (int i = 0; i < panelPics.Length; i++)
            {
                panelReady[i] = false;
                if (panelPics[i] != null) MyManagers.RwTextures.DisposeTex(ref panelPics[i]);
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("desk camera cleanup failed: " + e.Message); }
    }
}
