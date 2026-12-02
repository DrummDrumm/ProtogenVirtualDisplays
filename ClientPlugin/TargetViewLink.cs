using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Sandbox.Graphics;
using VRage.Render11.Resources;
using VRageMath;
using VRageRender;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The Target View plugin (StarCpt, on PluginHub), if it's loaded: whether its picture-in-picture shows, read from its own
/// settings and state (reflection), and putting that picture on a virtual screen while one shows "CAM - Target camera":
/// onto the screen's panel (a patch on its draw takes the picture before it's pasted onto the display), or, when panels
/// aren't available, by moving its picture over a flat screen. While you zoom or aim it's left on your HUD, as it does
/// those there. Only its live settings change, never its file, and its own spot comes back when the desk is off, and
/// while its config screen is open (that screen saves the live settings when it closes).
/// Client-side only: it's a camera view of the target you have locked.
/// </summary>
internal static class TargetViewLink
{
    private static bool searched;
    private static int frame;
    private static object settings;
    private static PropertyInfo pPos, pSize, pEnabled;
    private static FieldInfo fTarget, fControlled, fViewport, fZoom, fZoomAmount;
    private static PropertyInfo pPainting;
    private static Type configScreen;
    private static readonly Harmony harmony = new Harmony("ProtogenVirtualDisplays.TargetView");
    private static bool patched;
    /// <summary>The screens (a bit per slot) whose panels take the picture; the render thread reads it.</summary>
    private static int panelSlots;

    /// <summary>The picture can go onto a panel fixed in the cockpit, like the other screens.</summary>
    public static bool CanPanel => patched && SpriteRedirect.Panels && settings != null;

    /// <summary>Target View is loaded and turned on.</summary>
    public static bool Present { get; private set; }
    /// <summary>It's drawing its picture now (a target is locked while you're in a cockpit).</summary>
    public static bool Showing { get; private set; }

    /// <summary>Its picture is on a virtual screen now (put back where it was when the screens go).</summary>
    public static bool Held => heldPos != null;

    /// <summary>You're zooming its view or aiming in it: it draws that on your HUD, so the panel leaves it there.</summary>
    public static bool Busy
    {
        get
        {
            try
            {
                return fZoom?.GetValue(null) is true || (fZoomAmount?.GetValue(null) is float z && z > 0) || pPainting?.GetValue(null) is true;
            }
            catch { return false; }
        }
    }

    /// <summary>
    /// Target View's config screen is up (opening, open or closing): it saves the live position and size when it closes, so
    /// they're its own while it's there.
    /// </summary>
    private static bool ConfigOpen
    {
        get
        {
            if (configScreen == null) return false;
            try
            {
                foreach (var screen in Sandbox.Graphics.GUI.MyScreenManager.Screens)
                    if (screen != null && configScreen.IsInstanceOfType(screen)) return true;
            }
            catch { }
            return false;
        }
    }

    /// <summary>From Plugin.Init: patched before the first frame when Target View is loaded by then.</summary>
    public static void Init() => Find();

    public static void Dispose()
    {
        Volatile.Write(ref panelSlots, 0);
        try { harmony.UnpatchAll(harmony.Id); } catch { }
        patched = false;
    }

    public static void Update()
    {
        frame++;
        if (!searched && frame % 300 == 1) Find();
        if (settings == null) { Present = Showing = false; return; }
        if (Held && ConfigOpen) Place(null);   // before the screen can close and save the borrowed spot
        try
        {
            Present = pEnabled == null || (bool)pEnabled.GetValue(settings);
            Showing = Present && fTarget?.GetValue(null) != null && fControlled?.GetValue(null) != null;
            if (Showing && fViewport != null)
            {
                object vp = fViewport.GetValue(null);
                float F(string n) => Convert.ToSingle(vp.GetType().GetField(n)?.GetValue(vp) ?? 0f);
                if (F("Width") < 20 || F("Height") < 20) Showing = false;
            }
        }
        catch (Exception e)
        {
            Plugin.Log.Write("Target View link stopped: " + e.Message);
            settings = null; Present = Showing = false;
        }
    }

    private static void Find()
    {
        try
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetType("TargetView.Plugin", false) != null);
            if (asm == null) return;
            searched = true;
            var plugin = asm.GetType("TargetView.Plugin");
            settings = plugin.GetProperty("Settings", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            if (settings == null) { searched = false; return; }
            var st = settings.GetType();
            pPos = st.GetProperty("Position"); pSize = st.GetProperty("Size"); pEnabled = st.GetProperty("Enabled");
            var mgr = asm.GetType("TargetView.TargetViewManager");
            const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
            fTarget = mgr?.GetField("_target", any); fControlled = mgr?.GetField("_controlled", any); fViewport = mgr?.GetField("_lastViewport", any);
            if (pPos == null || pSize == null) { settings = null; return; }
            configScreen = asm.GetType("TargetView.Gui.MyGuiScreenPluginConfig", false);
            if (configScreen == null) Plugin.Log.Write("Target View: its config screen wasn't found; don't open it while its picture is on a virtual screen, or it saves the borrowed spot.");
            fZoom = mgr?.GetField("_zoom", any); fZoomAmount = mgr?.GetField("_zoomAmount", any); pPainting = mgr?.GetProperty("IsPainting", any);
            Patch(mgr);
            Plugin.Log.Write("Target View found: CAM - Target camera can show its picture on a virtual screen.");
        }
        catch (Exception e) { Plugin.Log.Write("Target View lookup failed: " + e.Message); settings = null; }
    }

    private static void Patch(Type manager)
    {
        if (patched) return;
        try
        {
            var draw = manager == null ? null : AccessTools.Method(manager, "Draw");
            var p = draw?.GetParameters();
            if (p == null || p.Length != 3 || p[1].Name != "targetViewTexture" || p[2].Name != "targetViewViewport")
            {
                Plugin.Log.Write("Target View: not the version this was written for, its screen stays flat to your view.");
                return;
            }
            // first, so others that draw on its window (Camera Overlays) see there's no window when the panel took it
            harmony.Patch(draw, postfix: new HarmonyMethod(typeof(TargetViewLink), nameof(Drawn)) { priority = Priority.First });
            patched = true;
        }
        catch (Exception e) { Plugin.Log.Write("Target View: its screen stays flat to your view (" + e.Message + ")"); }
    }

    /// <summary>
    /// Render thread, after Target View rendered its picture: onto the panels instead of the display. Reporting "nothing
    /// drawn" stops Target View pasting it.
    /// </summary>
    private static void Drawn(ref bool __result, ref IBorrowedRtvTexture targetViewTexture, MyViewport targetViewViewport)
    {
        int slots = Volatile.Read(ref panelSlots);
        if (slots == 0 || Busy) return;
        try
        {
            if (!__result || targetViewTexture == null)
            {
                // no picture this frame (target too close or far): black, not the last one frozen on the screen
                if (!DeskCamera.Drawing) DeskCamera.NoTargetPicture(slots);
                return;
            }
            if (!DeskCamera.TargetPicture(targetViewTexture, (int)targetViewViewport.Width, (int)targetViewViewport.Height, slots)) return;
            targetViewTexture.Release();
            targetViewTexture = null;
            __result = false;
        }
        catch (Exception e) { Plugin.Log.Throttled("Target View on a panel failed: " + e.Message); }
    }

    private static Vector2I? heldPos, heldSize;

    private static void Hold()
    {
        if (heldPos == null) { heldPos = (Vector2I)pPos.GetValue(settings); heldSize = (Vector2I)pSize.GetValue(settings); }
    }

    /// <summary>
    /// The target camera on panels: Target View renders at the panel's picture size (from a spot well inside the display,
    /// which it needs to render at all), and the picture goes to these screens. While you zoom or aim it's given back.
    /// </summary>
    public static void PlacePanel(int slots, Vector2 size)
    {
        if (Busy || ConfigOpen) { Place(null); return; }
        if (settings == null || pPos == null || pSize == null) return;
        try
        {
            var display = DisplaySize();
            float fit = Math.Min(1f, Math.Min((display.X - 2 * Edge) / size.X, (display.Y - 2 * Edge) / size.Y));
            var to = new Vector2I((int)(size.X * fit), (int)(size.Y * fit));
            if (to.X < 40 || to.Y < 40) { Place(null); return; }
            Hold();
            Move(new Vector2I(Edge, Edge), to);
            Volatile.Write(ref panelSlots, slots);
        }
        catch (Exception e) { Plugin.Log.Throttled("Target View placing failed: " + e.Message); }
    }

    /// <summary>How far inside the display's edges the picture is kept: more than a screen moves in one frame.</summary>
    private const int Edge = 32;

    /// <summary>
    /// The part of <paramref name="r"/> Target View may be given. It copies its picture to the display without checking it
    /// fits, and a copy reaching past an edge takes the graphics device down (the game crashes), so only the part well
    /// inside the display; with next to none of it there, a spot right off the display, which Target View skips.
    /// </summary>
    private static (Vector2I Pos, Vector2I Size) Inside(RectangleF r, Vector2I display)
    {
        int x0 = (int)Math.Ceiling(Math.Max(r.X, Edge)), y0 = (int)Math.Ceiling(Math.Max(r.Y, Edge));
        int x1 = (int)Math.Floor(Math.Min(r.X + r.Width, display.X - Edge)), y1 = (int)Math.Floor(Math.Min(r.Y + r.Height, display.Y - Edge));
        if (x1 - x0 < 40 || y1 - y0 < 40) return (new Vector2I(100000, 100000), new Vector2I(64, 48));
        return (new Vector2I(x0, y0), new Vector2I(x1 - x0, y1 - y0));
    }

    /// <summary>
    /// The display's size as the main thread can trust it. Not the renderer's back buffer resolution: that's whatever is
    /// being rendered right now (a camera feed's or Target View's own size), which moved the picture off for a frame.
    /// The smaller of the window and the main scene's picture, so the copy always fits.
    /// </summary>
    private static Vector2I DisplaySize()
    {
        var full = MyGuiManager.GetFullscreenRectangle();
        var size = new Vector2I(full.Width, full.Height);
        var main = DeskCamera.MainSize;
        return main.X > 0 && main.Y > 0 ? new Vector2I(Math.Min(size.X, main.X), Math.Min(size.Y, main.Y)) : size;
    }

    /// <summary>
    /// The renderer reads these as they change: the size is first cut to what fits at both spots, then the spot moves, then
    /// the size is set.
    /// </summary>
    private static void Move(Vector2I pos, Vector2I size)
    {
        var was = (Vector2I)pSize.GetValue(settings);
        if ((Vector2I)pPos.GetValue(settings) == pos && was == size) return;
        pSize.SetValue(settings, new Vector2I(Math.Min(was.X, size.X), Math.Min(was.Y, size.Y)));
        pPos.SetValue(settings, pos);
        pSize.SetValue(settings, size);
    }

    /// <summary>
    /// The target camera screen: Target View's picture goes to this rect (screen pixels), as far as it's on the display,
    /// while it's given, and back to its own spot when it's null.
    /// </summary>
    public static void Place(RectangleF? at)
    {
        Volatile.Write(ref panelSlots, 0);
        if (settings == null || pPos == null || pSize == null) return;
        try
        {
            if (at is RectangleF r && !ConfigOpen)
            {
                Hold();
                var (pos, size) = Inside(r, DisplaySize());
                Move(pos, size);
            }
            else if (heldPos != null)
            {
                Move(heldPos.Value, heldSize.Value);
                heldPos = heldSize = null;
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("Target View placing failed: " + e.Message); }
    }
}
