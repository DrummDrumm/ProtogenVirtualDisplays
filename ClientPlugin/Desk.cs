using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Blocks;
using Sandbox.Game.Gui;
using Sandbox.Game.World;
using Sandbox.Graphics;
using Sandbox.Graphics.GUI;
using Sandbox.ModAPI;
using Sandbox.ModAPI.Interfaces.Terminal;
using VRage.Game;
using VRage.Input;
using VRage.ModAPI;
using VRage.Utils;
using VRageMath;
using VRageRender;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The virtual desk: screens hanging in the cockpit in front of you while you sit in first person, fixed to the seat (not
/// to the HUD), so you look round at them with free look (hold Alt). Switched on and off per seat with the desk key
/// (default Ctrl+Shift+D), the cockpit toolbar action, the seat's terminal or /vd; it goes away when you leave the seat.
///
/// Each screen runs one app, picked per seat in its terminal ("Virtual Screens"). This plugin's own apps are the camera
/// feeds (camera blocks, camera groups, the dock camera), Target View's target camera and the Docking Assist (with the
/// Docking Solutions plugin). Other plugins and mods add theirs through the API (VdApi). The choice
/// is kept on this PC only.
///
/// How it draws: each screen has a spot in the cockpit (an angle from straight ahead and a distance from your eyes). Every
/// frame that spot is projected to the display with the camera as it is, and the app is drawn there at the size it has at
/// that distance, so it stays put in the cockpit as you look round. All on this PC; nothing is sent to the server.
/// </summary>
internal static class Desk
{
    public const int Slots = 12;
    /// <summary>Every screen slot: the seats' virtual screens first, then the HUD panels (Hud.Slots, from slot Slots on).</summary>
    public const int AllSlots = Slots + Hud.Slots;
    /// <summary>Target View's picture-in-picture as an app.</summary>
    public const string TargetKey = "targetview.pip";
    public const string DockViewKey = "dock.view";

    /// <summary>A flat camera or Target View screen is drawn this much bigger than its panel would be: the size the screens had before they were panels.</summary>
    private const double SizeBoost = 1.0;

    /// <summary>A seat's desk: where each screen hangs (its place on the layout grid) and the app on each.</summary>
    public sealed class SeatDesk
    {
        /// <summary>The screens' places on the grid, screen 1 first.</summary>
        public List<ScreenPlace> Layout = new List<ScreenPlace>();
        public int Count => Layout.Count;
        /// <summary>How far the screens hang from your eyes in this seat, in metres; below 0 = the /vd distance.</summary>
        public float Distance = -1;
        /// <summary>Switched on: the screens show whenever you sit in this seat in first person.</summary>
        public bool On;
        /// <summary>The screens' background, 0 (none: the panels float) to 100 (opaque) %.</summary>
        public int Opacity = 100;
        public float DistanceOrDefault => Distance > 0 ? Distance : VdConfig.Current.Distance;
        /// <summary>The ready-made layout last picked (the terminal's Sides / Centre switch).</summary>
        public bool Centred;
        public List<string> Apps = new List<string>();
        /// <summary>The seat as the ship's name, its place on the grid and its block type (see <see cref="Tag"/>); "" for none.</summary>
        public string Tag = "";
        /// <summary>The screens switched off one by one: bit i hides screen i (its app and place are kept).</summary>
        public int Hidden;

        public bool Shown(int i) => (Hidden & (1 << i)) == 0;
        public void Show(int i, bool on) { if (on) Hidden &= ~(1 << i); else Hidden |= 1 << i; }

        /// <summary>n screens: the last ones go, or new ones are put wherever there's room.</summary>
        public void SetCount(int n)
        {
            n = Math.Max(1, Math.Min(Slots, n));
            while (Layout.Count > n) Layout.RemoveAt(Layout.Count - 1);
            while (Layout.Count < n)
            {
                var p = DeskLayout.FreePlace(Layout, 3, ScreenShape.Classic) ?? DeskLayout.FreePlace(Layout, 2, ScreenShape.Classic) ?? DeskLayout.FreePlace(Layout, 1, ScreenShape.Square);
                if (p == null) break;
                Layout.Add(p.Value);
            }
        }

        /// <summary>Takes screen i away; the screens after it move up one (with their apps).</summary>
        public void Remove(int i)
        {
            if (i < 0 || i >= Layout.Count || Layout.Count <= 1) return;
            Layout.RemoveAt(i);
            if (i < Apps.Count) { Apps.RemoveAt(i); Apps.Add(""); }
            // the switches after it move up one with their screens
            int low = Hidden & ((1 << i) - 1), high = (Hidden >> (i + 1)) << i;
            Hidden = low | high;
        }

        /// <summary>A ready-made layout for the screens there are now.</summary>
        public void UsePreset(bool centred)
        {
            Centred = centred;
            Layout = DeskLayout.Preset(Math.Max(1, Count), centred);
        }
    }

    private sealed class Slot
    {
        /// <summary>Under another plugin's app: the screen's backing (and this plugin's own apps).</summary>
        public readonly VdCanvas Under = new VdCanvas();
        /// <summary>Shown instead when no plugin draws the app.</summary>
        public readonly VdCanvas Missing = new VdCanvas();
        /// <summary>Over everything: the screen's edge.</summary>
        public readonly VdCanvas Over = new VdCanvas();
        /// <summary>The Docking Assist's drawing state for this screen (Docking Solutions plugin).</summary>
        public object DockState;
        public string App = "";
        public int RecordedFrame = -1000;
        public float W, H;
        /// <summary>A panel's picture height in pixels (its render target's), held through small changes; 0 = drawn flat.</summary>
        public int TexH;
        /// <summary>The size the screen is drawn at, held through small changes.</summary>
        public float Size;
        public int Opacity = -1;
        public int ThemeVersion = -1;
        /// <summary>A camera screen: null while its feed shows, else why it doesn't.</summary>
        public string CamStatus;
        /// <summary>Another plugin (Camera Overlays) draws this camera feed's overlay, so the recording leaves the plain one out.</summary>
        public bool ExtOverlay;
        /// <summary>The frame Camera Overlays last drew nothing here: the plain overlay for a while.</summary>
        public int ExtFailed = -1000;
        // where it was last drawn, for clicking: a panel's place from the camera, or a flat screen's rect on the display
        public int HitFrame = -1000;
        public bool HitFlat;
        public RectangleF HitRect;
        public Vector3D HitCentre, HitRight, HitUp, HitNormal;
        public double HitW, HitH;
    }

    /// <summary>The view the screens were last drawn with: a point on the display back into the cockpit.</summary>
    private static Vector3D hitForward, hitRight, hitUp;
    private static double hitFocal;
    private static Rectangle hitFull;

    // the screens the cursor works on: cameras, the ship apps, and other plugins' apps when one of them takes the wheel or clicks
    private static bool Fresh(int i) => frame - slots[i].HitFrame <= 10 && (DeskCamera.IsGroup(slots[i].App) || DeskCamera.Block(slots[i].App) != null || ShipApps.Is(slots[i].App)
        || ((VdApi.HasWheel || VdApi.HasClick) && !string.IsNullOrEmpty(slots[i].App) && !Own(slots[i].App)));

    /// <summary>The thing to click at a point of a screen (its own pixels), the topmost first.</summary>
    public static bool ZoneAt(int slot, float x, float y, out VdCanvas.ClickZone zone)
    {
        var zones = slots[slot].Under.Zones;
        for (int i = zones.Count - 1; i >= 0; i--)
            if (zones[i].Rect.Contains(new Vector2(x, y))) { zone = zones[i]; return true; }
        zone = default;
        return false;
    }

    /// <summary>What the mouse wheel does at a point of a screen (its own pixels), the topmost first; null: nothing.</summary>
    public static Action<int> WheelAt(int slot, float x, float y)
    {
        var wheels = slots[slot].Under.Wheels;
        for (int i = wheels.Count - 1; i >= 0; i--)
            if (wheels[i].Rect.Contains(new Vector2(x, y))) return wheels[i].Turn;
        return null;
    }

    /// <summary>A screen with something to click is showing.</summary>
    public static bool Clickable => Enumerable.Range(0, AllSlots).Any(Fresh);

    /// <summary>Records a screen again at the next draw (what's on it changed).</summary>
    public static void Redraw(int slot) { if (slot >= 0 && slot < AllSlots) slots[slot].RecordedFrame = -1000; }

    /// <summary>The clickable screen under a point of the display, and the point in that screen's own pixels.</summary>
    public static bool ScreenAt(Vector2 mouse, out int slot, out string app, out float x, out float y, out float w, out float h)
    {
        slot = -1; app = null; x = y = w = h = 0;
        double sx = mouse.X - hitFull.X - hitFull.Width / 2.0, sy = hitFull.Height / 2.0 - (mouse.Y - hitFull.Y);
        Vector3D ray = hitForward * hitFocal + hitRight * sx + hitUp * sy;
        double nearest = double.MaxValue;
        for (int i = 0; i < AllSlots; i++)
        {
            if (!Fresh(i)) continue;
            var sl = slots[i];
            double u, v, at;
            if (sl.HitFlat)
            {
                u = (mouse.X - sl.HitRect.X) / sl.HitRect.Width;
                v = (mouse.Y - sl.HitRect.Y) / sl.HitRect.Height;
                at = 0;
            }
            else
            {
                double towards = Vector3D.Dot(ray, sl.HitNormal);
                if (towards < 1e-6) continue;
                at = Vector3D.Dot(sl.HitCentre, sl.HitNormal) / towards;
                var p = ray * at - sl.HitCentre;
                u = Vector3D.Dot(p, sl.HitRight) / sl.HitW + 0.5;
                v = 0.5 - Vector3D.Dot(p, sl.HitUp) / sl.HitH;
            }
            if (u < 0 || u > 1 || v < 0 || v > 1 || at > nearest) continue;
            nearest = at; slot = i; app = sl.App; w = sl.W; h = sl.H; x = (float)(u * sl.W); y = (float)(v * sl.H);
        }
        return slot >= 0;
    }

    private static readonly Slot[] slots = Enumerable.Range(0, AllSlots).Select(i => new Slot()).ToArray();
    private static int frame;

    /// <summary>The seat you're in has its virtual screens switched on (they show whenever you sit there, until switched off).</summary>
    public static bool Open => Seat() is MyCockpit seat && DeskFor(seat).On;

    /// <summary>It's on screen now: the seat's virtual screens (switched on, in first person) or the HUD panels.</summary>
    public static bool Showing { get; private set; }
    /// <summary>The HUD panels drew this frame.</summary>
    public static bool HudShowing { get; private set; }

    /// <summary>Not drawn this frame (the full-screen dock camera, a world unloading).</summary>
    public static void Hide()
    {
        Showing = false;
        TargetViewLink.Place(null);
    }

    /// <summary>A plugin's own app: drawn here, not by an app provider.</summary>
    private static bool Own(string key) =>
        key.Equals(TargetKey, StringComparison.OrdinalIgnoreCase) || key.Equals(DockViewKey, StringComparison.OrdinalIgnoreCase) || DeskCamera.IsCamera(key) || ShipApps.Is(key) || ScriptScreens.Is(key);

    // ------------------------------------------------------------------ switching it on

    /// <summary>Switches the virtual screens of the seat you're in on or off (saved for that seat).</summary>
    public static string Toggle() => Switch(!Open);

    public static string Switch(bool on)
    {
        var seat = Seat();
        if (seat == null) return "Virtual screens: sit in a cockpit or seat first.";
        Change(seat, d => d.On = on);
        if (!on) return "Virtual screens off for this seat.";
        var desk = DeskFor(seat);
        int n = desk.Apps.Take(desk.Count).Count(a => a.Length > 0);
        return n == 0 ? "Virtual screens: none set for this seat. Pick apps in its terminal (Virtual Screens)."
                      : "Virtual screens: " + n + " screen" + (n == 1 ? "" : "s") + ". Hold Alt and look round; " + KeyName() + " switches them off.";
    }

    private static string KeyName() => string.IsNullOrWhiteSpace(VdConfig.Current.Key) ? "/vd" : VdConfig.Current.Key;

    /// <summary>The cockpit seat you're sitting in (not a cryo pod), or null.</summary>
    public static MyCockpit Seat()
    {
        var c = MySession.Static?.ControlledEntity as MyCockpit;
        return c == null || c is MyCryoChamber || c.Closed ? null : c;
    }

    private static string keyText;
    private static HotKey? hotKey;
    private static MyKeys gameKey;

    /// <summary>Every frame: the desk key.</summary>
    public static void Update()
    {
        frame++;
        var seat = Seat();
        var input = MyInput.Static;
        var s = VdConfig.Current;
        if (input == null || MySession.Static == null) return;
        if (keyText != s.Key)
        {
            keyText = s.Key;
            hotKey = HotKey.Parse(keyText);
            gameKey = MyKeys.None;
            if (hotKey.HasValue && !hotKey.Value.IsNone && !Enum.TryParse(hotKey.Value.Key, true, out gameKey)) gameKey = MyKeys.None;
        }
        if (gameKey == MyKeys.None || !hotKey.HasValue || seat == null) return;
        var focus = MyScreenManager.GetScreenWithFocus();
        if (!(focus is MyGuiScreenGamePlay) && focus?.GetFriendlyName() != SharedCursor.Name) return;
        var k = hotKey.Value;
        if (!input.IsNewKeyPressed(gameKey)) return;
        if (input.IsAnyCtrlKeyPressed() != k.Ctrl || input.IsAnyAltKeyPressed() != k.Alt || input.IsAnyShiftKeyPressed() != k.Shift) return;
        MyAPIGateway.Utilities?.ShowNotification(Toggle(), 2000);
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>
    /// Called with the HUD's draw each frame. Each screen's spot in the cockpit is projected to the display with the camera
    /// as it is this frame, and the app is drawn there at the size it has at that distance, so it stays put in the cockpit
    /// as your head turns (and isn't hidden by the cockpit's own walls).
    /// </summary>
    public static void Draw()
    {
        Showing = false;
        HudShowing = false;
        DeskCamera.Begin();
        try
        {
            try { DrawDesk(); }
            catch (Exception e) { Plugin.Log.Throttled("virtual screens draw failed: " + e); }
            try { DrawHud(); }
            catch (Exception e) { Plugin.Log.Throttled("HUD panels draw failed: " + e); }
            Showing |= HudShowing;
        }
        finally
        {
            // Target View's picture: on its virtual screen while one shows it, else back where it was
            if (pipSlots != 0) TargetViewLink.PlacePanel(pipSlots, pipSize);
            else TargetViewLink.Place(pipAt);
            pipAt = null;
            pipSlots = 0;
            pipFlat = false;
            // the camera feeds asked for this frame (none = the renderer draws none)
            DeskCamera.End();
        }
    }

    private static void DrawDesk()
    {
        {
            if (!Open) return;
            var seat = Seat();
            var cam = MySector.MainCamera;
            if (seat == null || cam == null || !seat.IsInFirstPersonView) return;
            var desk = DeskFor(seat);
            var layout = desk.Layout;
            // the screens switched off one by one count as empty
            var apps = shownApps;
            for (int k = 0; k < Slots; k++) apps[k] = k < desk.Apps.Count && desk.Shown(k) ? desk.Apps[k] : "";
            if (!AnyShown(apps, layout.Count)) return;
            Showing = true;

            var s = VdConfig.Current;
            var m = seat.WorldMatrix;
            Vector3D eye = seat.GetHeadMatrix(false, false).Translation;
            float dist = Math.Max(0.4f, Math.Min(2.5f, desk.DistanceOrDefault));
            var full = MyGuiManager.GetFullscreenRectangle();
            var cm = cam.WorldMatrix;
            double f = (full.Height / 2.0) / Math.Tan(cam.FovWithZoom / 2);

            hitForward = cm.Forward; hitRight = cm.Right; hitUp = cm.Up; hitFocal = f; hitFull = full;
            int opacity = desk.Opacity;
            var placed = Place(layout, apps, eye, m, dist);
            for (int i = 0; i < layout.Count && i < Slots; i++)
            {
                var sl = slots[i];
                string app = apps[i] ?? "";
                if (app.Length == 0) continue;
                var pl = layout[i];
                bool target = app.Equals(TargetKey, StringComparison.OrdinalIgnoreCase);
                if (target && pipAt == null) pipAt = Offscreen(full);
                var (centre, dir, wm, hm) = placed[i];
                var d = centre - cam.Position;
                double z = Vector3D.Dot(d, cm.Forward);
                double range = Math.Max(0.15, d.Length());
                // all are drawn flat to your view when the panels couldn't be set up, and so is the Target View screen when
                // its picture can't be taken onto a panel (it then pastes it into a rect on the display)
                bool flat = !SpriteRedirect.Panels || (target && !TargetViewLink.CanPanel);
                if (!flat)
                {
                    if (z < -Math.Max(wm, hm)) continue;      // behind you
                    DrawPanel(sl, seat, app, i, pl, centre, dir, m.Up, wm, hm, (float)(hm / range * f), opacity);
                    if (target)
                    {
                        // the picture's size on that panel (inside the frame): what Target View renders at
                        float inset = Math.Max(2, sl.W / 64);
                        if (pipSlots == 0) pipSize = new Vector2(sl.W - 2 * inset, sl.H - 2 * inset);
                        pipSlots |= 1 << i;
                    }
                    continue;
                }
                if (z < 0.15) continue;
                sl.TexH = 0;
                double sx = full.Width / 2.0 + Vector3D.Dot(d, cm.Right) / z * f, sy = full.Height / 2.0 - Vector3D.Dot(d, cm.Up) / z * f;
                float w = (float)(wm * SizeBoost / range * f);
                w = Math.Max(64, (float)Math.Round(w / 16) * 16);   // whole steps, so it isn't redrawn for every pixel
                // and it keeps its size through small head movements (every size change redraws it, here and in app plugins)
                if (sl.Size > 0 && Math.Abs(w - sl.Size) < Math.Max(24, sl.Size * 0.06f)) w = sl.Size;
                sl.Size = w;
                float h = (float)Math.Round(w / pl.Aspect);
                float x0 = (float)(full.X + sx - w / 2), y0 = (float)(full.Y + sy - h / 2);
                if (x0 > full.X + full.Width || y0 > full.Y + full.Height || x0 + w < full.X || y0 + h < full.Y) continue;
                DrawFlat(sl, seat, app, i, x0, y0, w, h, opacity, s.DockFeed);
            }
        }
    }

    /// <summary>
    /// A screen drawn flat on the display at (x0, y0), w x h pixels: the camera feed or dock picture under it, the recorded
    /// app (recorded again about 6 times a second, every frame over a moving dock picture, or when its size changes), another
    /// plugin's app into its rect, and the edge over all.
    /// </summary>
    private static void DrawFlat(Slot sl, MyCockpit seat, string app, int i, float x0, float y0, float w, float h, int opacity, bool dockFeed)
    {
        // the Star Map mod's small map is up where this screen would be: it isn't drawn (or clicked) while the map shows.
        // (The 3D Star Map plugin's map window moves itself clear of drawn panels, so nothing steps aside for it here.)
        if (i < PreviewSlot && StarMapSignal.SideMapCovers(x0, y0, w, h)) return;
        bool target = app.Equals(TargetKey, StringComparison.OrdinalIgnoreCase);
        // Target View draws its camera picture itself: it's moved onto this screen (inside the frame); the first flat
        // screen showing it gets it, and none does while a panel has it
        if (target && pipSlots == 0 && !pipFlat)
        {
            pipFlat = true;
            float inset = Math.Max(2, w / 64);
            pipAt = new RectangleF(x0 + inset, y0 + inset, w - 2 * inset, h - 2 * inset);
        }
        // a camera feed: rendered by the game's renderer into this rect (inside the frame), under the HUD's sprites
        string camStatus = null;
        bool live = false;
        if (DeskCamera.IsCamera(app))
        {
            float inset = Math.Max(2, w / 64);
            float iw = w - 2 * inset, ih = h - 2 * inset;
            bool dock = app.Equals(DeskCamera.DockKey, StringComparison.OrdinalIgnoreCase);
            camStatus = DeskCamera.Show(i, seat, app, new RectangleF(x0 + inset, y0 + inset, iw, ih), dock ? DockingLink.LensFovY(iw, ih) : 0);
            // the dock feed's guidance moves with the ship: drawn again every frame
            live = dock && camStatus == null;
        }
        // the Docking Assist: the live dock camera picture in its view box, under its wireframes and tunnel
        else if (app.Equals(DockViewKey, StringComparison.OrdinalIgnoreCase))
        {
            var v = DockingLink.Ready ? DockingLink.Api.AssistViewBox(w, h) : Vector4.Zero;
            live = DockingLink.Ready && dockFeed && v.Z > 0 &&
                   DeskCamera.Show(i, seat, DeskCamera.DockKey, new RectangleF(x0 + v.X, y0 + v.Y, v.Z, v.W), DockingLink.LensFovY(v.Z, v.W)) == null;
            camStatus = live ? null : "";
        }
        // the picture: recorded again about 6 times a second (every frame over a moving dock picture), or when its size changes
        // a camera block's feed: Camera Overlays (when loaded) draws its overlay over the picture instead of the plain one
        bool ext = camStatus == null && VdApi.CameraOverlay != null && DeskCamera.IsCamera(app) && !app.Equals(DeskCamera.DockKey, StringComparison.OrdinalIgnoreCase)
                   && frame - sl.ExtFailed > 60;
        if (live || sl.App != app || sl.W != w || sl.H != h || sl.Opacity != opacity || sl.CamStatus != camStatus || sl.ThemeVersion != themeVersion || sl.ExtOverlay != ext || frame - sl.RecordedFrame >= 10)
        {
            sl.App = app; sl.W = w; sl.H = h; sl.Opacity = opacity; sl.CamStatus = camStatus; sl.ThemeVersion = themeVersion; sl.ExtOverlay = ext;
            sl.RecordedFrame = frame;
            Record(sl, seat, app, w, h, opacity / 100f, i);
        }
        sl.HitFrame = frame; sl.HitFlat = true; sl.HitRect = new RectangleF(x0, y0, w, h);
        sl.Under.Replay(x0, y0);
        if (ext && !DrawCameraOverlay(seat, app, i, x0, y0, w, h)) sl.ExtFailed = frame; // drew nothing: the plain overlay for a second
        // another plugin's app: it draws into the screen's rect itself
        if (!Own(app) && !DrawProvided(seat, app, i, new Vector4(x0, y0, w, h), opacity / 100f)) sl.Missing.Replay(x0, y0);
        sl.Over.Replay(x0, y0);
    }

    /// <summary>
    /// The HUD panels: each app switched on, drawn flat where it's placed on the display, whenever you sit in a seat (first
    /// or third person). They use the screen slots after the virtual screens', so both can show at once.
    /// </summary>
    private static void DrawHud()
    {
        if (!Hud.On) return;
        var seat = Seat();
        if (seat == null || MySector.MainCamera == null) return;
        var panels = Hud.Panels;
        if (panels.Count == 0) return;
        var full = MyGuiManager.GetFullscreenRectangle();
        if (full.Width <= 0 || full.Height <= 0) return;
        float aspect = (float)full.Width / full.Height;
        int opacity = VdConfig.Current.HudTransparent ? 0 : 100;
        bool dockFeed = VdConfig.Current.DockFeed;
        for (int k = 0; k < panels.Count && k < Hud.Slots; k++)
        {
            var p = panels[k];
            if (!p.On || p.App.Length == 0) continue;
            var fit = p.Copy();
            Hud.FitTo(fit, aspect);
            float h = (float)Math.Round(fit.H * full.Height), w = (float)Math.Round(h * fit.Aspect);
            if (w < 16 || h < 16) continue;
            float x0 = (float)Math.Round(full.X + fit.X * full.Width), y0 = (float)Math.Round(full.Y + fit.Y * full.Height);
            int i = Slots + k;
            var sl = slots[i];
            sl.TexH = 0;
            HudShowing = true;
            DrawFlat(sl, seat, p.App, i, x0, y0, w, h, opacity, dockFeed);
        }
    }

    /// <summary>The HUD tab's preview: the panels' own pictures, kept apart from the ones drawn on the HUD.</summary>
    private static readonly Slot[] previewSlots = Enumerable.Range(0, Hud.Slots).Select(i => new Slot()).ToArray();
    private static int previewFrame;
    /// <summary>
    /// The slot numbers the preview draws apps under, after every real screen's (AllSlots and on): apps that keep a size or
    /// state per slot would otherwise mix up the preview's small copy with the panel on the HUD.
    /// </summary>
    public const int PreviewSlot = AllSlots;

    /// <summary>Counts the HUD tab's preview frames: once per preview drawn, so each app is recorded again every 10th.</summary>
    public static void NextPreviewFrame() => previewFrame++;

    /// <summary>
    /// Draws HUD panel k's app into a rect of the settings window's preview (screen pixels), as it looks on the HUD, scaled
    /// down. Camera pictures and Target View's picture aren't drawn there (the frame and its name are). False if there's
    /// nothing to draw it for (not in a seat, no app).
    /// </summary>
    public static bool DrawPreview(int k, string app, float x0, float y0, float w, float h)
    {
        if (k < 0 || k >= Hud.Slots || string.IsNullOrEmpty(app) || w < 16 || h < 16) return false;
        var seat = Seat();
        if (seat == null) return false;
        var sl = previewSlots[k];
        int opacity = VdConfig.Current.HudTransparent ? 0 : 100;
        bool camera = DeskCamera.IsCamera(app) || app.Equals(DockViewKey, StringComparison.OrdinalIgnoreCase);
        string camStatus = camera ? "Camera picture shows in game" : null;
        if (sl.App != app || sl.W != w || sl.H != h || sl.Opacity != opacity || sl.CamStatus != camStatus || sl.ThemeVersion != themeVersion
            || previewFrame - sl.RecordedFrame >= 10 || sl.RecordedFrame > previewFrame)
        {
            sl.App = app; sl.W = w; sl.H = h; sl.Opacity = opacity; sl.CamStatus = camStatus; sl.ThemeVersion = themeVersion; sl.ExtOverlay = false;
            sl.RecordedFrame = previewFrame;
            Record(sl, seat, app, w, h, opacity / 100f, PreviewSlot + k);
        }
        sl.Under.Replay(x0, y0);
        if (!Own(app) && !camera && !DrawProvided(seat, app, PreviewSlot + k, new Vector4(x0, y0, w, h), opacity / 100f)) sl.Missing.Replay(x0, y0);
        sl.Over.Replay(x0, y0);
        return true;
    }

    // ------------------------------------------------------------------ the second screen's screens

    /// <summary>The second screen's screens at most, and the slot numbers they draw apps under (after the previews').</summary>
    public const int SecondSlots = 8, SecondSlot = PreviewSlot + Hud.Slots;
    private static readonly Slot[] secondSlots = Enumerable.Range(0, SecondSlots).Select(i => new Slot()).ToArray();
    /// <summary>Another plugin's app on a second-screen screen, as its renderer calls (SpriteRedirect.Capture).</summary>
    private static readonly VdCanvas[] secondProvided = Enumerable.Range(0, SecondSlots).Select(i => new VdCanvas()).ToArray();
    private static int secondFrame;

    /// <summary>Counts the second screen's pictures: each app is recorded again every few (or at once when asked).</summary>
    public static void NextSecondFrame() => secondFrame++;

    /// <summary>
    /// Second-screen screen k's app at w x h window pixels, recorded again when due, as what the window paints (moved by
    /// x0, y0). Its own apps are drawn as on the HUD; another plugin's app draws as usual, its renderer calls kept instead
    /// of drawn. Camera and Target View pictures aren't on the second screen (their frame and a note are). False with no
    /// seat or no app.
    /// </summary>
    public static bool RecordSecond(int k, string app, float x0, float y0, float w, float h, List<SecondOp> into)
    {
        if (k < 0 || k >= SecondSlots || string.IsNullOrEmpty(app) || w < 16 || h < 16) return false;
        var seat = Seat();
        if (seat == null) return false;
        var sl = secondSlots[k];
        bool camera = DeskCamera.IsCamera(app) || app.Equals(DockViewKey, StringComparison.OrdinalIgnoreCase) || app.Equals(TargetKey, StringComparison.OrdinalIgnoreCase);
        string camStatus = camera ? "The picture shows in game only" : null;
        int slot = SecondSlot + k;
        bool own = Own(app);
        if (sl.App != app || sl.W != w || sl.H != h || sl.CamStatus != camStatus || sl.ThemeVersion != themeVersion
            || secondFrame - sl.RecordedFrame >= 6 || sl.RecordedFrame > secondFrame)
        {
            sl.App = app; sl.W = w; sl.H = h; sl.Opacity = 100; sl.CamStatus = camStatus; sl.ThemeVersion = themeVersion; sl.ExtOverlay = false;
            sl.RecordedFrame = secondFrame;
            Record(sl, seat, app, w, h, 1f, slot);
        }
        // another plugin's app: drawn every time, kept as its renderer calls
        var got = secondProvided[k];
        got.Clear();
        bool provided = false;
        if (!own && !camera)
        {
            SpriteRedirect.Capture = got;
            try { provided = DrawProvided(seat, app, slot, new Vector4(0, 0, w, h), 1f); }
            finally { SpriteRedirect.Capture = null; }
        }
        sl.Under.Export(into, x0, y0);
        if (provided) got.Export(into, x0, y0);
        else if (!own) sl.Missing.Export(into, x0, y0);
        sl.Over.Export(into, x0, y0);
        return true;
    }

    private static readonly Slot[] secondPreviewSlots = Enumerable.Range(0, SecondSlots).Select(i => new Slot()).ToArray();

    /// <summary>
    /// The 2nd Screen tab's preview: second-screen screen k's app drawn into a rect of the settings window (screen pixels),
    /// solid, with the second screen's frame, under slot numbers of its own. False with no seat or app.
    /// </summary>
    public static bool DrawSecondPreview(int k, string app, float x0, float y0, float w, float h)
    {
        if (k < 0 || k >= SecondSlots || string.IsNullOrEmpty(app) || w < 16 || h < 16) return false;
        var seat = Seat();
        if (seat == null) return false;
        var sl = secondPreviewSlots[k];
        int slot = SecondSlot + SecondSlots + k;
        bool camera = DeskCamera.IsCamera(app) || app.Equals(DockViewKey, StringComparison.OrdinalIgnoreCase);
        string camStatus = camera ? "The picture shows in game only" : null;
        if (sl.App != app || sl.W != w || sl.H != h || sl.CamStatus != camStatus || sl.ThemeVersion != themeVersion
            || previewFrame - sl.RecordedFrame >= 10 || sl.RecordedFrame > previewFrame)
        {
            sl.App = app; sl.W = w; sl.H = h; sl.Opacity = 100; sl.CamStatus = camStatus; sl.ThemeVersion = themeVersion; sl.ExtOverlay = false;
            sl.RecordedFrame = previewFrame;
            Record(sl, seat, app, w, h, 1f, slot);
        }
        sl.Under.Replay(x0, y0);
        if (!Own(app) && !camera && !DrawProvided(seat, app, slot, new Vector4(x0, y0, w, h), 1f)) sl.Missing.Replay(x0, y0);
        sl.Over.Replay(x0, y0);
        return true;
    }

    /// <summary>Forces second-screen screen k to be recorded again at the next picture (a click changed it).</summary>
    public static void RedrawSecond(int k) { if (k >= 0 && k < SecondSlots) secondSlots[k].RecordedFrame = -1000; }

    /// <summary>The thing to click at a point of second-screen screen k (its own pixels), the topmost first.</summary>
    public static bool SecondZoneAt(int k, float x, float y, out VdCanvas.ClickZone zone)
    {
        zone = default;
        if (k < 0 || k >= SecondSlots) return false;
        var zones = secondSlots[k].Under.Zones;
        for (int i = zones.Count - 1; i >= 0; i--)
            if (zones[i].Rect.Contains(new Vector2(x, y))) { zone = zones[i]; return true; }
        return false;
    }

    /// <summary>What the mouse wheel does at a point of second-screen screen k; null: nothing.</summary>
    public static Action<int> SecondWheelAt(int k, float x, float y)
    {
        if (k < 0 || k >= SecondSlots) return null;
        var wheels = secondSlots[k].Under.Wheels;
        for (int i = wheels.Count - 1; i >= 0; i--)
            if (wheels[i].Rect.Contains(new Vector2(x, y))) return wheels[i].Turn;
        return null;
    }

    /// <summary>The seat the screens read their ship from (the one you're in), for the second screen's clicks.</summary>
    public static MyCockpit SeatNow => Seat();

    /// <summary>An app drawn by this plugin (not by another plugin through the API).</summary>
    public static bool IsOwn(string app) => Own(app);

    // ------------------------------------------------------------------ panels fixed in the cockpit

    /// <summary>A panel's picture heights: the materials made for each screen, shape and height.</summary>
    private static readonly int[] TexHeights = { 256, 384, 512, 768, 1024 };

    private static string MaterialName(int slot, ScreenShape shape, int h) => "ProtogenVD_" + slot + "_" + shape + "_" + h;

    /// <summary>Each screen, shape and height's material name and ID, built once so drawing a panel makes no strings.</summary>
    private static readonly (string Name, MyStringId Id)[,,] materials = MakeMaterialNames();

    private static (string, MyStringId)[,,] MakeMaterialNames()
    {
        var shapes = (ScreenShape[])Enum.GetValues(typeof(ScreenShape));
        int maxShape = 0;
        foreach (var s in shapes) maxShape = Math.Max(maxShape, (int)s);
        var res = new (string, MyStringId)[Slots, maxShape + 1, TexHeights.Length];
        for (int i = 0; i < Slots; i++)
            foreach (var s in shapes)
                for (int k = 0; k < TexHeights.Length; k++)
                {
                    string name = MaterialName(i, s, TexHeights[k]);
                    res[i, (int)s, k] = (name, MyStringId.GetOrCompute(name));
                }
        return res;
    }

    /// <summary>This frame's apps with the screens switched off left empty (reused each frame).</summary>
    private static readonly string[] shownApps = new string[Slots];

    /// <summary>Any app on the first count screens.</summary>
    private static bool AnyShown(IList<string> apps, int count)
    {
        for (int i = 0; i < count && i < apps.Count; i++) if (apps[i].Length > 0) return true;
        return false;
    }

    /// <summary>Place's results and working space, reused each frame.</summary>
    private static readonly (Vector3D Centre, Vector3D Dir, double W, double H)[] placeRes = new (Vector3D, Vector3D, double, double)[Slots];
    private static readonly int[] placeGroup = new int[Slots];

    private static bool materialsMade;

    /// <summary>
    /// A render-target material for every screen, shape and picture height, made once when the plugin loads: each frame a
    /// panel's sprites are drawn into its material's target, and a billboard with that material shows them in the cockpit.
    /// </summary>
    public static void MakeMaterials()
    {
        if (materialsMade) return;
        materialsMade = true;
        try
        {
            for (int i = 0; i < Slots; i++)
                foreach (ScreenShape shape in Enum.GetValues(typeof(ScreenShape)))
                    foreach (int h in TexHeights)
                    {
                        var id = MyStringId.GetOrCompute(MaterialName(i, shape, h));
                        int w = (int)Math.Round(h * DeskLayout.ShapeW(shape) / 3f);
                        MyTransparentMaterials.AddMaterial(new MyTransparentMaterial(id, MyTransparentMaterialTextureType.RenderTarget, null, null, 1f,
                            false, false, Vector4.One, Vector4.Zero, Vector4.Zero, Vector4.Zero, false, false, targetSize: new Vector2I(w, h)));
                    }
            // each screen's camera picture (its texture comes from the feed, so the size here isn't used)
            for (int i = 0; i < Slots; i++)
                MyTransparentMaterials.AddMaterial(new MyTransparentMaterial(MyStringId.GetOrCompute(SpriteRedirect.PicturePrefix + i), MyTransparentMaterialTextureType.RenderTarget,
                    null, null, 1f, false, false, Vector4.One, Vector4.Zero, Vector4.Zero, Vector4.Zero, false, false, targetSize: new Vector2I(4, 3)));
        }
        catch (Exception e) { Plugin.Log.Write("screen materials failed: " + e.Message); }
    }

    /// <summary>
    /// Where each screen hangs: (centre, facing direction, width, height in metres). A screen alone is flat, faces your eyes from
    /// where it hangs, is upright to the seat and as wide as its angle on the grid. Screens that share an edge on the grid (with
    /// an app on them) are one group, laid on one flat plane that faces your eyes from the group's middle, so they keep one angle
    /// and their edges meet. A group wider or taller than 120° can't be one flat plane: its screens hang alone. The array is
    /// reused each frame: only its first min(layout count, Slots) entries are this frame's.
    /// </summary>
    private static (Vector3D Centre, Vector3D Dir, double W, double H)[] Place(IList<ScreenPlace> layout, IList<string> apps, Vector3D eye, MatrixD m, double dist)
    {
        int n = Math.Min(layout.Count, Slots);
        var res = placeRes;
        var group = placeGroup;
        for (int i = 0; i < n; i++) group[i] = i;
        int Root(int i) { while (group[i] != i) i = group[i] = group[group[i]]; return i; }
        bool Shown(int i) => i < apps.Count && apps[i].Length > 0;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                if (Shown(i) && Shown(j) && Touch(layout[i], layout[j])) group[Root(i)] = Root(j);

        Vector3D Dir(double yawDeg, double pitchDeg)
        {
            double y = MathHelper.ToRadians(yawDeg), p = MathHelper.ToRadians(pitchDeg);
            return Vector3D.Normalize(m.Forward * Math.Cos(p) * Math.Cos(y) + m.Right * Math.Cos(p) * Math.Sin(y) + m.Up * Math.Sin(p));
        }
        for (int i = 0; i < n; i++)
        {
            var pl = layout[i];
            // the group's box on the grid, in cells
            int x0 = pl.X, y0 = pl.Y, x1 = pl.X + pl.CellsW, y1 = pl.Y + pl.CellsH, r = Root(i);
            for (int j = 0; j < n; j++)
                if (j != i && Root(j) == r)
                {
                    var o = layout[j];
                    x0 = Math.Min(x0, o.X); y0 = Math.Min(y0, o.Y); x1 = Math.Max(x1, o.X + o.CellsW); y1 = Math.Max(y1, o.Y + o.CellsH);
                }
            if ((x1 - x0) * DeskLayout.Cell > 120 || (y1 - y0) * DeskLayout.Cell > 120) { x0 = pl.X; y0 = pl.Y; x1 = pl.X + pl.CellsW; y1 = pl.Y + pl.CellsH; }
            var dir = Dir((x0 + x1) / 2.0 * DeskLayout.Cell, -(y0 + y1) / 2.0 * DeskLayout.Cell);
            // metres per cell on the plane: the group's width spans its angle, as a lone screen's does
            double cell = 2 * dist * Math.Tan(MathHelper.ToRadians((x1 - x0) * DeskLayout.Cell) / 2) / (x1 - x0);
            Vector3D up = m.Up - dir * Vector3D.Dot(m.Up, dir);
            if (up.LengthSquared() < 1e-8) up = m.Up; else up.Normalize();
            Vector3D right = Vector3D.Cross(dir, up);
            double dx = pl.X + pl.CellsW / 2.0 - (x0 + x1) / 2.0, dy = pl.Y + pl.CellsH / 2.0 - (y0 + y1) / 2.0;   // grid y counts down
            res[i] = (eye + dir * dist + right * (dx * cell) - up * (dy * cell), dir, pl.CellsW * cell, pl.CellsH * cell);
        }
        return res;
    }

    /// <summary>Two screens sharing part of an edge (not just a corner).</summary>
    private static bool Touch(ScreenPlace a, ScreenPlace b)
    {
        bool side = (a.X + a.CellsW == b.X || b.X + b.CellsW == a.X) && a.Y < b.Y + b.CellsH && b.Y < a.Y + a.CellsH;
        bool stack = (a.Y + a.CellsH == b.Y || b.Y + b.CellsH == a.Y) && a.X < b.X + b.CellsW && b.X < a.X + a.CellsW;
        return side || stack;
    }

    /// <summary>
    /// A screen as a flat panel fixed in the cockpit: its sprites (this plugin's and the app plugin's, moved there by
    /// SpriteRedirect) are drawn into its render target, and the panel is a billboard with that material, so it stays put
    /// and is seen at an angle as you look round.
    /// </summary>
    private static void DrawPanel(Slot sl, MyCockpit seat, string app, int i, ScreenPlace pl, Vector3D centre, Vector3D dir, Vector3D seatUp, double wm, double hm, float pxH, int opacity)
    {
        // how sharp: the height it shows at, in the materials' steps, held through small changes (each change redraws it)
        int texH = sl.TexH;
        if (texH == 0 || pxH > texH * 1.25f || pxH < texH * 0.55f)
        {
            texH = TexHeights[TexHeights.Length - 1];
            foreach (int t in TexHeights) if (t >= pxH * 0.9f) { texH = t; break; }
        }
        sl.TexH = texH;
        float w = (float)Math.Round(texH * pl.Aspect), h = texH;
        var (mat, matId) = materials[i, (int)pl.Shape, Array.IndexOf(TexHeights, texH)];
        // a camera screen (or the Docking Assist's live dock camera): the feed's picture goes on a second panel just behind
        // this one, in the box the screen leaves clear for it; null status = the feed shows
        string camStatus = "";
        bool live = false;
        var picBox = Vector4.Zero;
        bool dockCam = app.Equals(DeskCamera.DockKey, StringComparison.OrdinalIgnoreCase);
        if (DeskCamera.IsCamera(app))
        {
            float inset = Math.Max(2, w / 64), iw = w - 2 * inset, ih = h - 2 * inset;
            camStatus = DeskCamera.Show(i, seat, app, new RectangleF(0, 0, iw, ih), dockCam ? DockingLink.LensFovY(iw, ih) : 0, true);
            live = dockCam && camStatus == null;   // the dock camera's guidance moves with the ship
            picBox = new Vector4(inset, inset, iw, ih);
        }
        else if (app.Equals(DockViewKey, StringComparison.OrdinalIgnoreCase))
        {
            var v = DockingLink.Ready ? DockingLink.Api.AssistViewBox(w, h) : Vector4.Zero;
            live = DockingLink.Ready && VdConfig.Current.DockFeed && v.Z > 0 &&
                   DeskCamera.Show(i, seat, DeskCamera.DockKey, new RectangleF(0, 0, v.Z, v.W), DockingLink.LensFovY(v.Z, v.W), true) == null;
            camStatus = live ? null : "";
            picBox = v;
        }
        bool target = app.Equals(TargetKey, StringComparison.OrdinalIgnoreCase);
        if (target && TargetViewLink.Showing && !TargetViewLink.Busy)
        {
            float inset = Math.Max(2, w / 64);
            camStatus = null;
            picBox = new Vector4(inset, inset, w - 2 * inset, h - 2 * inset);
        }
        bool ext = camStatus == null && VdApi.CameraOverlay != null && DeskCamera.IsCamera(app) && !dockCam && frame - sl.ExtFailed > 60;
        if (live || sl.App != app || sl.W != w || sl.H != h || sl.Opacity != opacity || sl.CamStatus != camStatus || sl.ThemeVersion != themeVersion || sl.ExtOverlay != ext || frame - sl.RecordedFrame >= 10)
        {
            sl.App = app; sl.W = w; sl.H = h; sl.Opacity = opacity; sl.CamStatus = camStatus; sl.ThemeVersion = themeVersion; sl.ExtOverlay = ext;
            sl.RecordedFrame = frame;
            Record(sl, seat, app, w, h, opacity / 100f, i);
        }
        // the target is filled anew every frame (the renderer keeps a frame's sprites only)
        sl.Under.Replay(0, 0, mat);
        SpriteRedirect.Target = mat;
        try
        {
            if (ext && !DrawCameraOverlay(seat, app, i, 0, 0, w, h)) sl.ExtFailed = frame; // drew nothing: the plain overlay for a second
            if (target && camStatus == null) DrawTargetOverlay(picBox);
            if (!Own(app) && !DrawProvided(seat, app, i, new Vector4(0, 0, w, h), opacity / 100f)) sl.Missing.Replay(0, 0, mat);
        }
        finally { SpriteRedirect.Target = null; }
        sl.Over.Replay(0, 0, mat);

        Vector3D up = seatUp - dir * Vector3D.Dot(seatUp, dir);
        if (up.LengthSquared() < 1e-8) return;
        up.Normalize();
        Vector3D right = Vector3D.Cross(dir, up);
        sl.HitFrame = frame; sl.HitFlat = false; sl.HitCentre = centre - MySector.MainCamera.Position;
        sl.HitRight = right; sl.HitUp = up; sl.HitNormal = dir; sl.HitW = wm; sl.HitH = hm;
        // The picture's billboard first, the screen's after it: these billboards (after the scene's post-processing, so their
        // colours are the sprites' own; cockpit walls in front still hide them) don't write depth and aren't sorted, so the
        // later one is on top, whatever the distances. The other way round, the picture covered the screen's overlay.
        if (camStatus == null && picBox.Z > 0 && picBox.W > 0)
        {
            // the picture's box on the screen (texture pixels, y down), a few millimetres behind it
            double cx = (picBox.X + picBox.Z / 2) / w - 0.5, cy = (picBox.Y + picBox.W / 2) / h - 0.5;
            Vector3D at = centre + right * (cx * wm) - up * (cy * hm) + dir * 0.004;
            MyTransparentGeometry.AddBillboardOriented(MyStringId.GetOrCompute(SpriteRedirect.PicturePrefix + i), Vector4.One, at, (Vector3)(-right), (Vector3)up,
                (float)(picBox.Z / w * wm / 2), (float)(picBox.W / h * hm / 2), Vector2.Zero, MyBillboard.BlendTypeEnum.PostPP);
        }
        MyTransparentGeometry.AddBillboardOriented(matId, Vector4.One, centre, (Vector3)(-right), (Vector3)up,
            (float)(wm / 2), (float)(hm / 2), Vector2.Zero, MyBillboard.BlendTypeEnum.PostPP);
    }

    private static RectangleF? pipAt;
    /// <summary>A flat screen took Target View's picture this frame (the first one does).</summary>
    private static bool pipFlat;
    private static int pipSlots;
    private static Vector2 pipSize;
    /// <summary>Bumped when the theme changes, so the screens are recorded again.</summary>
    private static int themeVersion => VdTheme.Main.PackedValue.GetHashCode() ^ VdTheme.Background.PackedValue.GetHashCode() * 31 ^ (VdTheme.Font ?? "").GetHashCode();

    /// <summary>Asks the app providers, in order, to draw the app; false = none of them knows it.</summary>
    private static bool DrawProvided(MyCockpit seat, string app, int slot, Vector4 rect, float opacity)
    {
        foreach (var p in VdApi.Providers)
        {
            try { if (p.Draw(seat, app, slot, rect, opacity)) return true; }
            catch (Exception e) { Plugin.Log.Throttled(p.Name + " failed to draw " + app + ": " + e.Message); }
        }
        return false;
    }

    /// <summary>Camera Overlays' overlay over a camera block's (or group's) picture; false if it drew nothing.</summary>
    private static bool DrawCameraOverlay(MyCockpit seat, string app, int index, float x0, float y0, float w, float h)
    {
        var cam = DeskCamera.IsGroup(app) ? DeskCamera.Current(seat, index, app).Camera : DeskCamera.Block(app);
        if (cam == null) return false;
        string caption = DeskCamera.IsGroup(app) ? DeskCamera.GroupCaption(seat, index, app) : cam.CustomName?.ToString() ?? "CAMERA";
        float inset = Math.Max(2, w / 64);
        try
        {
            return VdApi.CameraOverlay(cam, caption, new Vector4(x0 + inset, y0 + inset, w - 2 * inset, h - 2 * inset), MathHelper.ToRadians(DeskCamera.FovDegrees(cam)));
        }
        catch (Exception e)
        {
            Plugin.Log.Throttled(VdApi.CameraOverlayName + " camera overlay failed: " + e.Message);
            return false;
        }
    }

    /// <summary>Camera Overlays' overlay over the target camera's picture on a panel (on a flat screen it draws its own).</summary>
    private static void DrawTargetOverlay(Vector4 box)
    {
        if (VdApi.TargetOverlay == null) return;
        try { VdApi.TargetOverlay(box); }
        catch (Exception e) { Plugin.Log.Throttled(VdApi.TargetOverlayName + " target overlay failed: " + e.Message); }
    }

    /// <summary>Somewhere off the display, for Target View's picture while its screen is out of sight.</summary>
    private static RectangleF Offscreen(Rectangle full) => new RectangleF(full.X + full.Width + 100, full.Y + full.Height + 100, 64, 48);

    /// <summary>Corner brackets round a box (a camera feed's frame).</summary>
    private static void Brackets(VdCanvas c, float x, float y, float w, float h, float th, Color col, float l)
    {
        c.Rect(x, y, l, th, col); c.Rect(x, y, th, l, col);
        c.Rect(x + w - l, y, l, th, col); c.Rect(x + w - th, y, th, l, col);
        c.Rect(x, y + h - th, l, th, col); c.Rect(x, y + h - l, th, l, col);
        c.Rect(x + w - l, y + h - th, l, th, col); c.Rect(x + w - th, y + h - l, th, l, col);
    }

    /// <summary>Two lines in the middle of a screen: a title and why there's nothing else.</summary>
    private static void Message(VdCanvas c, float W, float H, string title, string msg)
    {
        float px = Math.Max(10, H / 12);
        c.Text(title, W / 2, H / 2 - px * 1.4f, px, VdTheme.Main, Align.Center, false);
        c.Text(msg, W / 2, H / 2 + px * 0.2f, px * 0.8f, VdTheme.Dim, Align.Center, false);
    }

    /// <summary>Records one screen into its canvases, like an LCD of W x H pixels.</summary>
    private static void Record(Slot sl, MyCockpit seat, string app, float W, float H, float opacity, int index)
    {
        var c = sl.Under;
        c.Clear(); sl.Missing.Clear(); sl.Over.Clear();
        string key = app.ToLowerInvariant();
        float pad = Math.Max(2, W / 128);
        bool target = key == TargetKey;
        bool feed = DeskCamera.IsCamera(key);
        // the Docking Assist with the live dock picture in its view box: it draws its own backing round it
        bool liveDock = key == DockViewKey && sl.CamStatus == null;
        // the screen's backing: opaque like a real screen at 100%, see-through below that; the camera's picture is drawn
        // by Target View (or our camera feed) under the sprites, so nothing goes over it while it shows
        // the console-style apps paint their own colour over the whole screen at the same opacity instead
        bool detail = false, ship = ShipApps.Is(key);
        // a ship app may be zoomed into one of its panels, or showing its details
        string shown = ship ? ShipNav.Shown(seat, index, key, out detail).ToLowerInvariant() : key;
        bool script = ScriptScreens.Is(key);
        bool ownBack = script || (!detail && ShipApps.OwnBackdrop(shown));   // a script screen paints its LCD's own colour
        ReactorApp.VdBackdrop = opacity;
        int appFrom = c.Count;
        if (!(target && TargetViewLink.Showing && !(TargetViewLink.CanPanel && TargetViewLink.Busy)) && !(feed && sl.CamStatus == null) && !liveDock && !ownBack && opacity > 0)
        {
            // one rect, the theme's background over black, so its opacity is exactly the setting
            var bg = VdTheme.Background;
            float ba = bg.A / 255f;
            c.Rect(0, 0, W, H, VdTheme.A(new Color((int)(bg.R * ba), (int)(bg.G * ba), (int)(bg.B * ba)), opacity));
        }
        if (ship)
        {
            ShipNav.Draw(c, sl.Over, seat, index, key, W, H, VdCursor.Screen == index);
            // what's under the mouse, outlined and named
            if (VdCursor.Key.Slot == index)
            {
                var r = VdCursor.Key.Rect;
                float th = Math.Max(1, H / 200);
                sl.Over.Rect(r.X, r.Y, r.Width, th, VdTheme.Text);
                sl.Over.Rect(r.X, r.Y + r.Height - th, r.Width, th, VdTheme.Text);
                sl.Over.Rect(r.X, r.Y, th, r.Height, VdTheme.Text);
                sl.Over.Rect(r.X + r.Width - th, r.Y, th, r.Height, VdTheme.Text);
                if (VdCursor.Key.Name != null)
                {
                    float px = Math.Max(10, Math.Min(18, H / 26));
                    float tw = Math.Min(r.Width, VdCursor.Key.Name.Length * px * 0.62f + px);
                    sl.Over.Rect(r.X, r.Y, tw, px * 1.3f, new Color(0, 0, 0, 220));
                    sl.Over.Text(VdCursor.Key.Name, r.X + px * 0.4f, r.Y + px * 0.15f, px, VdTheme.Text, Align.Left, true);
                }
            }
        }
        else if (script) ScriptScreens.Draw(c, seat, app, W, H, opacity);
        else if (target)
        {
            if (!TargetViewLink.Showing)
                Message(c, W, H, "TARGET CAMERA", TargetViewLink.Present ? "No target locked" : "Target View plugin not loaded");
            else if (TargetViewLink.CanPanel && TargetViewLink.Busy)
                Message(c, W, H, "TARGET CAMERA", "On your HUD while you zoom or aim");
        }
        else if (feed)
        {
            string name = key == DeskCamera.DockKey ? "DOCK CAMERA"
                        : DeskCamera.IsGroup(key) ? DeskCamera.GroupCaption(seat, index, app)
                        : (DeskCamera.Block(key)?.CustomName?.ToString() ?? "CAMERA").ToUpperInvariant();
            if (sl.CamStatus != null) Message(c, W, H, name, sl.CamStatus.Length > 0 ? sl.CamStatus : "No picture");
            else if (key == DeskCamera.DockKey)
            {
                // the dock camera's guidance, as on the full-screen dock camera, lined up with the picture
                float inset = Math.Max(2, W / 64);
                if (DockingLink.DrawOverlay(c, seat, inset, inset, W - 2 * inset, H - 2 * inset, ref sl.DockState, opacity)) appFrom = c.Count;
            }
            else if (sl.ExtOverlay) { /* Camera Overlays draws it, every frame */ }
            else
            {
                // a camera block's overlay: frame corners and a crosshair, and the camera's name and zoom
                float k = Math.Max(0.4f, H / 400f), inset = Math.Max(2, W / 64);
                var col = VdTheme.A(VdTheme.Main, 0.75f);
                float th = Math.Max(1, 1.5f * k), m = inset + 8 * k;
                Brackets(c, m, m, W - 2 * m, H - 2 * m, th, col, 24 * k);
                float cx = W / 2, cy = H / 2, gap = 6 * k, arm = 14 * k;
                c.Rect(cx - gap - arm, cy - th / 2, arm, th, col); c.Rect(cx + gap, cy - th / 2, arm, th, col);
                c.Rect(cx - th / 2, cy - gap - arm, th, arm, col); c.Rect(cx - th / 2, cy + gap, th, arm, col);
                var cam = DeskCamera.IsGroup(key) ? DeskCamera.Current(seat, index, app).Camera : DeskCamera.Block(key);
                if (cam != null)
                {
                    float zp = Math.Max(8, H / 26);
                    string zoom = "FOV " + DeskCamera.FovDegrees(cam).ToString("0") + "°";
                    float foot = DeskCamera.IsHub(key) ? CamHotbar.Height(W, H) : 0;
                    c.Text(zoom, W - m - 4 * k, H - m - zp - 4 * k - foot, zp, VdTheme.A(VdTheme.Text, 0.8f), Align.Right, true);
                }
                // the feed's name in a corner, over the picture
                float px = Math.Max(8, H / 22);
                c.Rect(pad, pad, Math.Min(W - 2 * pad, px * (name.Length * 0.62f + 1.2f)), px * 1.5f, VdTheme.A(Color.Black, 0.45f));
                c.Text(name, pad + px * 0.5f, pad + px * 0.25f, px, VdTheme.Main, Align.Left, false);
            }
        }
        else if (key == DockViewKey)
        {
            // a Docking Solutions that fades its own drawing to the opacity: not faded again here
            if (DockingLink.Ready && DockingLink.DrawAssist(c, seat, W, H, ref sl.DockState, liveDock, opacity)) appFrom = c.Count;
            else Message(c, W, H, "DOCKING ASSIST", DockingLink.NotLoaded);
        }
        else
        {
            // another plugin's app: drawn by it between Under and Over; if none does, this says why
            Message(sl.Missing, W, H, app.ToUpperInvariant(),
                VdApi.Providers.Count == 0 ? "Needs the plugin that provides it" : "App not available");
        }
        // the app's own dark boxes go see-through with the background (a quarter of them stays, so the panels still read),
        // and with none (a transparent HUD panel) they go, like Damage Control's: only lines, text and bright marks stay
        c.FadeFills(appFrom, opacity <= 0 ? 0 : 0.25f + 0.75f * opacity, W, H);
        // a thin frame, so the screen's edge reads against the cockpit: the player's colour for screens or HUD panels, or none
        var o = sl.Over;
        var edge = Frames.Color(index >= SecondSlot ? VdConfig.Current.SecondFrame : index >= Slots ? VdConfig.Current.HudFrame : VdConfig.Current.DeskFrame);
        // on the second screen itself the window draws the frame (SecondScreenHub.DrawFrame), in the same colour
        if (edge.HasValue && !(index >= SecondSlot && index < SecondSlot + SecondSlots))
        {
            float e = Math.Max(1, W / 256);
            o.Rect(0, 0, W, e, edge.Value); o.Rect(0, H - e, W, e, edge.Value);
            o.Rect(0, 0, e, H, edge.Value); o.Rect(W - e, 0, e, H, edge.Value);
        }
        if (DeskCamera.IsHub(key))
        {
            var names = DeskCamera.GroupNames(seat?.CubeGrid);
            string group = DeskCamera.GroupOf(seat, index, app);
            var (_, cameraAt, cameras) = DeskCamera.Current(seat, index, app);
            CamHotbar.Draw(ReactorApp.Vd(o, W, H), W, H, names, names.FindIndex(n => n.Equals(group, StringComparison.OrdinalIgnoreCase)), cameras, cameraAt, VdTheme.Main, VdTheme.Text,
                           VdCursor.Hover.Slot == index ? VdCursor.Hover.Kind : CamHotbar.Kind.None, VdCursor.Hover.Index);
        }
    }

    // ------------------------------------------------------------------ which app on which screen

    /// <summary>The desk a seat starts with until it's set: the default apps and layout (the Seats not set yet page).</summary>
    public static SeatDesk DefaultDesk()
    {
        var s = VdConfig.Current;
        var d = new SeatDesk { Apps = Split(s.Apps), Layout = DeskLayout.Parse(s.Layout) ?? DeskLayout.Preset(6, false), Hidden = s.Hidden };
        while (d.Apps.Count < Slots) d.Apps.Add("");
        return d;
    }

    /// <summary>A seat's desk (its own settings, else the default one). Null seat: the default desk. "" = no app.</summary>
    public static SeatDesk DeskFor(IMyEntity seat)
    {
        var map = Parse(VdConfig.Current.Seats);
        if (seat == null || !Find(map, seat, out long key, out var d)) d = DefaultDesk();
        else
        {
            // found under the seat's old ID (the ship came back from a hangar or a paste), or the ship was renamed: keep
            // the settings under its new ID and name from now on
            string tag = Tag(seat);
            if (key != seat.EntityId || (tag != null && d.Tag != tag))
            {
                long id = seat.EntityId;
                VdConfig.Change(s =>
                {
                    var m = Parse(s.Seats);
                    if (!m.TryGetValue(key, out var own)) return;
                    m.Remove(key);
                    if (tag != null) own.Tag = tag;
                    m[id] = own;
                    s.Seats = Format(m);
                });
            }
        }
        while (d.Apps.Count < Slots) d.Apps.Add("");
        if (d.Layout.Count == 0) d.Layout = DeskLayout.Preset(6, false);
        return d;
    }

    /// <summary>The seat has settings of its own (else it shows the default desk).</summary>
    public static bool HasOwn(IMyEntity seat) => seat != null && Find(Parse(VdConfig.Current.Seats), seat, out _, out _);

    /// <summary>
    /// A seat's saved desk: under its entity ID, else (the ID changed: the server's hangar, a blueprint paste) the one saved
    /// for the same ship name, grid place and block type whose old seat is gone, so a second copy of a ship doesn't take
    /// the first one's settings.
    /// </summary>
    private static bool Find(Dictionary<long, SeatDesk> map, IMyEntity seat, out long key, out SeatDesk d)
    {
        key = seat.EntityId;
        if (map.TryGetValue(key, out d)) return true;
        string tag = Tag(seat);
        if (tag != null)
            foreach (var kv in map)
                if (kv.Value.Tag == tag && !MyEntities.EntityExists(kv.Key)) { key = kv.Key; d = kv.Value; return true; }
        d = null;
        return false;
    }

    /// <summary>
    /// What stays the same when a ship comes back from the hangar with new IDs: the ship's name, the seat's place on the
    /// grid and its block type, hashed (FNV-1a) to 16 hex digits. Null for anything that isn't a block.
    /// </summary>
    private static string Tag(IMyEntity seat)
    {
        if (!(seat is VRage.Game.ModAPI.IMyCubeBlock b) || b.CubeGrid == null) return null;
        var p = b.Position;
        string text = b.CubeGrid.CustomName + "|" + p.X + "," + p.Y + "," + p.Z + "|" + b.BlockDefinition.SubtypeId;
        ulong h = 14695981039346656037UL;
        foreach (char ch in text) { h ^= ch; h *= 1099511628211UL; }
        return h.ToString("x16");
    }

    /// <summary>Changes one seat's desk and saves it (on this PC); a null seat changes the default desk.</summary>
    public static void Change(IMyEntity seat, Action<SeatDesk> change)
    {
        var d = DeskFor(seat);
        change(d);
        if (d.Layout.Count == 0) d.SetCount(1);
        if (seat == null)
        {
            VdConfig.Change(s => { s.Apps = string.Join(",", d.Apps.Take(Slots)); s.Layout = DeskLayout.Format(d.Layout); s.Hidden = d.Hidden; });
            return;
        }
        d.Tag = Tag(seat) ?? d.Tag;
        VdConfig.Change(s =>
        {
            var map = Parse(s.Seats);
            map[seat.EntityId] = d;
            s.Seats = Format(map);
        });
    }

    /// <summary>Forgets a seat's own settings: it shows the default desk again (its on / off is kept).</summary>
    public static void Forget(IMyEntity seat)
    {
        if (seat == null) return;
        bool on = DeskFor(seat).On;
        VdConfig.Change(s =>
        {
            var map = Parse(s.Seats);
            map.Remove(seat.EntityId);
            s.Seats = Format(map);
        });
        if (on) Change(seat, d => d.On = true);
    }

    private static string Format(Dictionary<long, SeatDesk> map) => string.Join(" ", map.Select(kv => kv.Key + ":" + FormatOne(kv.Value)));

    /// <summary>One desk without its seat ID: "count:c|s:apps:distance:on:opacity:layout:tag:hidden".</summary>
    internal static string FormatOne(SeatDesk d) =>
        d.Count + ":" + (d.Centred ? "c" : "s") + ":" + string.Join(",", d.Apps) +
        ":" + (d.Distance > 0 ? d.Distance.ToString("0.00", CultureInfo.InvariantCulture) : "") +
        ":" + (d.On ? "1" : "0") + ":" + d.Opacity + ":" + DeskLayout.Format(d.Layout) + ":" + d.Tag + ":" + d.Hidden.ToString(CultureInfo.InvariantCulture);

    /// <summary>A desk written by FormatOne, or null.</summary>
    internal static SeatDesk ParseOne(string text) => Parse("0:" + (text ?? "")).TryGetValue(0, out var d) ? d : null;

    public static void SetApp(IMyEntity seat, int slot, string app) => Change(seat, d => d.Apps[slot] = app ?? "");

    private static List<string> Split(string text) => (text ?? "").Split(',').Select(a => Renamed(a.Trim())).Take(Slots).ToList();

    /// <summary>
    /// Apps that moved to another plugin, under their new keys: the old SDX2 System Map's route info is now the Route
    /// Planner's, and its whole-route view is gone (the new map's own view takes its screen).
    /// </summary>
    public static string Renamed(string key)
    {
        if (string.Equals(key, "map.info", StringComparison.OrdinalIgnoreCase)) return "route.info";
        if (string.Equals(key, "map.route", StringComparison.OrdinalIgnoreCase)) return "map.preview";
        return key;
    }

    /// <summary>"id:count:c|s:app,app,...:distance:on:opacity:layout:tag:hidden" per seat (no layout: the Sides or Centre one for the count) (distance empty = default), space separated (the first prototype's "id:app,app,..." still reads).</summary>
    private static Dictionary<long, SeatDesk> Parse(string text)
    {
        var map = new Dictionary<long, SeatDesk>();
        foreach (var part in (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var f = part.Split(':');
            if (f.Length < 2 || !long.TryParse(f[0], out long id)) continue;
            var d = new SeatDesk();
            int count = 6;
            if (f.Length >= 4)
            {
                if (int.TryParse(f[1], out int n)) count = Math.Max(1, Math.Min(Slots, n));
                d.Centred = f[2] == "c";
                d.Apps = Split(f[3]);
                if (f.Length >= 5 && float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float m))
                    d.Distance = Math.Max(MinDistance, Math.Min(MaxDistance, m));
                d.On = f.Length >= 6 && f[5] == "1";
                if (f.Length >= 7 && int.TryParse(f[6], out int op)) d.Opacity = Math.Max(0, Math.Min(100, op));
                if (f.Length >= 8) d.Layout = DeskLayout.Parse(f[7]) ?? new List<ScreenPlace>();
                if (f.Length >= 9) d.Tag = f[8];
                if (f.Length >= 10 && int.TryParse(f[9], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hid)) d.Hidden = hid & ((1 << Slots) - 1);
            }
            else d.Apps = Split(f[1]);
            if (d.Layout.Count == 0) d.Layout = DeskLayout.Preset(count, d.Centred);
            while (d.Apps.Count < Slots) d.Apps.Add("");
            map[id] = d;
        }
        return map;
    }

    // ------------------------------------------------------------------ the cockpit terminal and toolbar

    private static readonly List<IMyTerminalControl> controls = new List<IMyTerminalControl>();
    private static IMyTerminalControlListbox screenList, appList;
    /// <summary>The terminal slider's range for a seat's screen distance, in metres.</summary>
    internal const float MinDistance = 0.7f, MaxDistance = 1.5f;
    private static IMyTerminalControlCombobox content;
    private static IMyTerminalControlOnOffSwitch powerSwitch;
    /// <summary>The virtual screen highlighted in each seat's terminal (not saved).</summary>
    private static readonly Dictionary<long, int> selectedScreen = new Dictionary<long, int>();

    private static int Selected(IMyTerminalBlock b)
    {
        int n = DeskFor(b).Count;
        return selectedScreen.TryGetValue(b.EntityId, out int i) ? Math.Max(0, Math.Min(n - 1, i)) : 0;
    }

    /// <summary>Where screen i hangs, in words.</summary>
    private static string Where(SeatDesk d, int i) => i < d.Layout.Count ? DeskLayout.Where(d.Layout[i]) + ", " + DeskLayout.ShapeName(d.Layout[i].Shape) : "";

    /// <summary>The cockpits and seats on this ship (and anything on it by rotors, pistons and hinges), the one you sit in first.</summary>
    public static List<MyCockpit> SeatsOn(MyCockpit seat)
    {
        var list = new List<MyCockpit>();
        if (seat?.CubeGrid == null) return list;
        try
        {
            var grids = MyCubeGridGroups.Static.Mechanical.GetGroup(seat.CubeGrid)?.Nodes.Select(n => n.NodeData).ToList() ?? new List<MyCubeGrid> { seat.CubeGrid };
            foreach (var g in grids)
                foreach (var b in g.GetFatBlocks())
                    if (b is MyCockpit c && !(c is MyCryoChamber) && !c.Closed && c != seat) list.Add(c);
        }
        catch (Exception e) { Plugin.Log.Throttled("seat list failed: " + e.Message); }
        list.Sort((x, y) => string.Compare(x.DisplayNameText ?? "", y.DisplayNameText ?? "", StringComparison.OrdinalIgnoreCase));
        list.Insert(0, seat);
        return list;
    }

    /// <summary>
    /// Everything a virtual screen can show: the app providers' apps (other plugins, through the API),
    /// then Target View's camera, the Docking Assist and dock camera (Docking Solutions), the ship's tagged script screens and texts,
    /// and its camera groups and cameras.
    /// </summary>
    public static List<(string Key, string Label, string Tip)> Apps(IMyEntity seat = null)
    {
        var list = new List<(string Key, string Label, string Tip)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in VdApi.Providers)
        {
            try
            {
                foreach (var a in p.Apps(seat as VRage.Game.ModAPI.IMyCubeBlock) ?? new List<VRage.MyTuple<string, string, string>>())
                    if (!string.IsNullOrEmpty(a.Item1) && !Own(a.Item1) && seen.Add(a.Item1)) list.Add((a.Item1, a.Item2 ?? a.Item1, a.Item3 ?? ""));
            }
            catch (Exception e) { Plugin.Log.Throttled(p.Name + " app list failed: " + e.Message); }
        }
        // the drive status's single-drive panels: only for the drives this ship has
        int drives = 4;
        try { if (seat is MyCubeBlock cb && cb.CubeGrid != null) drives = Math.Max(1, DriveStatus.Read(cb.CubeGrid).Drives.Count); } catch { }
        foreach (var a in ShipApps.All)
        {
            var panel = Panels.ByKey(a.Key);
            if (panel != null && panel.ParentKey == ShipApps.Drives && panel.Slug.StartsWith("drive", StringComparison.Ordinal)
                && int.TryParse(panel.Slug.Substring(5), out int n) && n > drives) continue;
            if (seen.Add(a.Key)) list.Add(a);
        }
        if (seen.Add(TargetKey))
            list.Add((TargetKey, "CAM - Target camera", "The Target View plugin's camera view of your locked target, moved onto this screen"));
        // live camera feeds: your connector's dock camera, and every camera block on this ship you may use
        if (DockingLink.Ready && seen.Add(DockViewKey))
            list.Add((DockViewKey, "DOCK - Docking Assist", "The Docking Assist (Docking Solutions plugin), with the live dock camera picture in its view box"));
        if (DockingLink.Ready && seen.Add(DeskCamera.DockKey))
            list.Add((DeskCamera.DockKey, DeskCamera.Label(DeskCamera.DockKey), "Live view from your connector's face, looking out (the dock camera's view), on this screen"));
        if (seen.Add(DeskCamera.HubKey))
            list.Add((DeskCamera.HubKey, DeskCamera.Label(DeskCamera.HubKey),
                "All the ship's camera groups on one screen, with a hotbar: step along it with the toolbar's \"Virtual Screens: next / previous camera group\", and through a group's cameras with \"next / previous camera\""));
        if (seat is MyCubeBlock tagged)
            foreach (var a in ScriptScreens.Apps(tagged.CubeGrid))
                if (seen.Add(a.Key)) list.Add(a);
        if (seat is MyCubeBlock gb)
            foreach (var (name, count) in DeskCamera.Groups(gb.CubeGrid))
            {
                string key = DeskCamera.GroupKey(name);
                if (seen.Add(key)) list.Add((key, DeskCamera.Label(key) + " (" + count + ")",
                    "Live view from one camera of the group \"" + name + "\" at a time: step through them with the toolbar's \"Virtual Screens: next / previous camera\", or a camera's own \"Show on virtual screen\""));
            }
        if (seat is MyCubeBlock block)
            foreach (var cam in DeskCamera.Cameras(block.CubeGrid))
            {
                string key = DeskCamera.Prefix + cam.EntityId;
                if (seen.Add(key)) list.Add((key, DeskCamera.Label(key), "Live view from the camera block \"" + cam.CustomName + "\" (its own zoom), on this screen"));
            }
        return list;
    }

    private static string AppName(string key, IMyEntity seat)
    {
        if (DeskCamera.IsCamera(key)) return DeskCamera.Label(key);
        foreach (var a in Apps(seat)) if (a.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) return a.Label;
        return ScriptScreens.Is(key) ? ScriptScreens.NameOf(key) : key;
    }

    private static string FirstApp(IMyEntity seat) => Apps(seat).Select(a => a.Key).FirstOrDefault() ?? TargetKey;
    private static bool registered;

    public static void Register()
    {
        if (registered) return;
        var tc = MyAPIGateway.TerminalControls;
        if (tc == null) return;
        // the ids keep their old Protogen_Desk names, so toolbar slots and terminal layouts carry over
        if (controls.Count == 0)
        {
            var sep = tc.CreateControl<IMyTerminalControlSeparator, IMyCockpit>("Protogen_DeskSep");
            sep.Visible = IsSeat;
            controls.Add(sep);
            var label = tc.CreateControl<IMyTerminalControlLabel, IMyCockpit>("Protogen_DeskLabel");
            label.Label = MyStringId.GetOrCompute("Virtual Screens (Protogen Virtual Displays, this PC only)");
            label.Visible = IsSeat;
            controls.Add(label);
            var power = tc.CreateControl<IMyTerminalControlOnOffSwitch, IMyCockpit>("Protogen_DeskOn");
            power.Title = MyStringId.GetOrCompute("Virtual screens");
            power.Tooltip = MyStringId.GetOrCompute("On: the virtual screens come up whenever you sit in this seat in first person. " + KeyName() + " or the toolbar action switches them too.");
            power.OnText = MyStringId.GetOrCompute("On");
            power.OffText = MyStringId.GetOrCompute("Off");
            power.Visible = IsSeat;
            power.Getter = b => DeskFor(b).On;
            power.Setter = (b, on) => Change(b, d => d.On = on);
            controls.Add(power);
            powerSwitch = power;
            var count = tc.CreateControl<IMyTerminalControlCombobox, IMyCockpit>("Protogen_DeskCount");
            count.Title = MyStringId.GetOrCompute("Number of virtual screens");
            count.Tooltip = MyStringId.GetOrCompute("How many virtual screens hang round you in this seat when you call them up (" + KeyName() + ").");
            count.Visible = IsSeat;
            count.ComboBoxContent = items =>
            {
                for (int n = 1; n <= Slots; n++)
                    items.Add(new MyTerminalControlComboBoxItem { Key = n, Value = MyStringId.GetOrCompute(n + (n == 1 ? " screen" : " screens")) });
            };
            count.Getter = b => DeskFor(b).Count;
            count.Setter = (b, n) => { Change(b, d => d.SetCount((int)n)); screenList?.UpdateVisual(); content?.UpdateVisual(); appList?.UpdateVisual(); };
            controls.Add(count);
            var centre = tc.CreateControl<IMyTerminalControlOnOffSwitch, IMyCockpit>("Protogen_DeskCentre");
            centre.Title = MyStringId.GetOrCompute("Virtual screen layout");
            centre.Tooltip = MyStringId.GetOrCompute("Puts this seat's screens in a ready-made layout. Centre: a row straight ahead (two rows of three for six). Sides: left, right, far left, far right, overhead, low centre, keeping the forward view clear. Place each screen yourself in the settings window's Screens tab (Ctrl+Alt+V).");
            centre.OnText = MyStringId.GetOrCompute("Centre");
            centre.OffText = MyStringId.GetOrCompute("Sides");
            centre.Visible = IsSeat;
            centre.Getter = b => DeskFor(b).Centred;
            centre.Setter = (b, on) => { Change(b, d => d.UsePreset(on)); screenList?.UpdateVisual(); };
            controls.Add(centre);
            var distance = tc.CreateControl<IMyTerminalControlSlider, IMyCockpit>("Protogen_DeskDistance");
            distance.Title = MyStringId.GetOrCompute("Virtual screen distance");
            distance.Tooltip = MyStringId.GetOrCompute("How far the virtual screens hang from your eyes in this seat, " + MinDistance.ToString("0.0") + " to " + MaxDistance.ToString("0.0") + " m.");
            distance.Visible = IsSeat;
            distance.SetLimits(MinDistance, MaxDistance);
            distance.Getter = b => Math.Max(MinDistance, Math.Min(MaxDistance, DeskFor(b).DistanceOrDefault));
            distance.Setter = (b, v) => Change(b, d => d.Distance = (float)Math.Round(Math.Max(MinDistance, Math.Min(MaxDistance, v)), 2));
            distance.Writer = (b, sb) => sb.Append(DeskFor(b).DistanceOrDefault.ToString("0.00")).Append(" m");
            controls.Add(distance);
            var opacitySlider = tc.CreateControl<IMyTerminalControlSlider, IMyCockpit>("Protogen_DeskOpacity");
            opacitySlider.Title = MyStringId.GetOrCompute("Virtual screen background");
            opacitySlider.Tooltip = MyStringId.GetOrCompute("How solid the virtual screens' backgrounds are: 100% opaque like a real screen, lower to see the cockpit through them, 0% for no background (the panels float).");
            opacitySlider.Visible = IsSeat;
            opacitySlider.SetLimits(0, 100);
            opacitySlider.Getter = b => DeskFor(b).Opacity;
            opacitySlider.Setter = (b, v) => Change(b, d => d.Opacity = (int)Math.Round(Math.Max(0, Math.Min(100, v)) / 5) * 5);
            opacitySlider.Writer = (b, sb) => sb.Append(DeskFor(b).Opacity).Append(DeskFor(b).Opacity == 0 ? "% (none)" : "%");
            controls.Add(opacitySlider);
            // like the game's own LCD Panels: pick a screen, its content, then the app
            var list = tc.CreateControl<IMyTerminalControlListbox, IMyCockpit>("Protogen_DeskScreens");
            list.Title = MyStringId.GetOrCompute("Virtual Screens");
            list.Tooltip = MyStringId.GetOrCompute("The virtual desk's screens in this seat. Pick one, then its content and app below.");
            list.Visible = IsSeat;
            list.Multiselect = false;
            list.VisibleRowsCount = 8; // scrolls past 8
            list.ListContent = (b, items, selected) =>
            {
                var d = DeskFor(b);
                int sel = Selected(b);
                for (int i = 0; i < d.Count; i++)
                {
                    string app = d.Apps[i];
                    var item = new MyTerminalControlListBoxItem(MyStringId.GetOrCompute("Virtual Screen " + (i + 1) + " (" + Where(d, i) + ")"),
                        MyStringId.GetOrCompute(app.Length == 0 ? "Nothing on it" : AppName(app, b)), i);
                    items.Add(item);
                    if (i == sel) selected.Add(item);
                }
            };
            list.ItemSelected = (b, chosen) =>
            {
                if (chosen.Count == 0 || !(chosen[0].UserData is int i)) return;
                selectedScreen[b.EntityId] = i;
                content?.UpdateVisual();
                appList?.UpdateVisual();
            };
            controls.Add(list);
            screenList = list;

            content = tc.CreateControl<IMyTerminalControlCombobox, IMyCockpit>("Protogen_DeskContent");
            content.Title = MyStringId.GetOrCompute("Content");
            content.Tooltip = MyStringId.GetOrCompute("What the selected virtual screen shows: nothing, or an app.");
            content.Visible = IsSeat;
            content.ComboBoxContent = items =>
            {
                items.Add(new MyTerminalControlComboBoxItem { Key = 0, Value = MyStringId.GetOrCompute("None") });
                items.Add(new MyTerminalControlComboBoxItem { Key = 1, Value = MyStringId.GetOrCompute("Apps") });
            };
            content.Getter = b => DeskFor(b).Apps[Selected(b)].Length > 0 ? 1 : 0;
            content.Setter = (b, k) =>
            {
                int i = Selected(b);
                // Apps on an empty screen starts it on the first app; None clears it
                Change(b, d => d.Apps[i] = k == 0 ? "" : d.Apps[i].Length > 0 ? d.Apps[i] : FirstApp(b));
                appList?.UpdateVisual();
                screenList?.UpdateVisual();
            };
            controls.Add(content);

            appList = tc.CreateControl<IMyTerminalControlListbox, IMyCockpit>("Protogen_DeskApp");
            appList.Title = MyStringId.GetOrCompute("App");
            appList.Tooltip = MyStringId.GetOrCompute("The app on the selected virtual screen (Target View's target camera, other plugins' apps, and live camera feeds: the dock camera and this ship's camera blocks).");
            appList.Visible = IsSeat;
            appList.Multiselect = false;
            appList.VisibleRowsCount = 8;
            appList.ListContent = (b, items, selected) =>
            {
                string cur = DeskFor(b).Apps[Selected(b)];
                var none = new MyTerminalControlListBoxItem(MyStringId.GetOrCompute("None"), MyStringId.GetOrCompute("Nothing on this screen"), "");
                items.Add(none);
                if (cur.Length == 0) selected.Add(none);
                foreach (var a in Apps(b))
                {
                    var item = new MyTerminalControlListBoxItem(MyStringId.GetOrCompute(a.Label), MyStringId.GetOrCompute(a.Tip), a.Key);
                    items.Add(item);
                    if (a.Key.Equals(cur, StringComparison.OrdinalIgnoreCase)) selected.Add(item);
                }
            };
            appList.ItemSelected = (b, chosen) =>
            {
                if (chosen.Count == 0 || !(chosen[0].UserData is string key)) return;
                SetApp(b, Selected(b), key);
                content?.UpdateVisual();
                screenList?.UpdateVisual();
            };
            controls.Add(appList);
            AddSeatAction(tc, "Protogen_Desk", "Virtual Screens: on / off", "Toggle", () => { Say(Toggle()); powerSwitch?.UpdateVisual(); }, sb => sb.Append(Open ? "On" : "Off"));
            AddSeatAction(tc, "Protogen_DeskCamNext", "Virtual Screens: next camera in group", "Increase", () => Say(DeskCamera.Cycle(1)), sb => sb.Append("Cam+"));
            AddSeatAction(tc, "Protogen_DeskCamPrev", "Virtual Screens: previous camera in group", "Decrease", () => Say(DeskCamera.Cycle(-1)), sb => sb.Append("Cam-"));
            AddSeatAction(tc, "Protogen_DeskGroupNext", "Virtual Screens: next camera group", "Increase", () => Say(DeskCamera.CycleGroup(1)), sb => sb.Append("Grp+"));
            AddSeatAction(tc, "Protogen_DeskGroupPrev", "Virtual Screens: previous camera group", "Decrease", () => Say(DeskCamera.CycleGroup(-1)), sb => sb.Append("Grp-"));
            // on a camera block (drag it from the cockpit's toolbar config, or a group of cameras): show this camera
            var show = tc.CreateAction<IMyCameraBlock>("Protogen_DeskCamShow");
            show.Name = new StringBuilder("Show on virtual screen");
            show.Icon = @"Textures\GUI\Icons\Actions\Start.dds";
            show.ValidForGroups = false;
            show.Enabled = b => true;
            show.Action = b =>
            {
                try { Say(DeskCamera.Select(b as MyCameraBlock)); }
                catch (Exception e) { Plugin.Log.Throttled("desk camera select failed: " + e.Message); }
            };
            cameraActions.Add(show);
        }
        tc.CustomActionGetter += AddActions;
        tc.CustomControlGetter += AddControls;
        registered = true;
    }

    private static readonly List<IMyTerminalAction> seatActions = new List<IMyTerminalAction>();
    private static readonly List<IMyTerminalAction> cameraActions = new List<IMyTerminalAction>();

    /// <summary>A toolbar action on every cockpit and control seat (added on this PC only, run on this PC when pressed).</summary>
    private static void AddSeatAction(IMyTerminalControls tc, string id, string name, string icon, Action run, Action<StringBuilder> writer)
    {
        var a = tc.CreateAction<Sandbox.ModAPI.IMyShipController>(id);
        a.Name = new StringBuilder(name);
        a.Icon = @"Textures\GUI\Icons\Actions\" + icon + ".dds";
        a.ValidForGroups = false;
        a.Enabled = b => true;
        a.Action = b =>
        {
            try { run(); }
            catch (Exception e) { Plugin.Log.Throttled("toolbar action failed: " + e.Message); }
        };
        a.Writer = (b, sb) => { try { writer(sb); } catch { } };
        seatActions.Add(a);
    }

    private static void Say(string msg)
    {
        try { MyAPIGateway.Utilities?.ShowNotification(msg, 2500); } catch { }
    }

    private static void AddActions(IMyTerminalBlock block, List<IMyTerminalAction> list)
    {
        if (block is Sandbox.ModAPI.IMyShipController) list.AddRange(seatActions);
        if (block is IMyCameraBlock) list.AddRange(cameraActions);
    }

    public static void Unregister()
    {
        if (!registered) return;
        try { MyAPIGateway.TerminalControls.CustomActionGetter -= AddActions; } catch { }
        try { MyAPIGateway.TerminalControls.CustomControlGetter -= AddControls; } catch { }
        registered = false;
    }

    private static bool IsSeat(IMyTerminalBlock b) => b is IMyCockpit && !(b is IMyCryoChamber);

    /// <summary>The game's own LCD controls (MyMultiTextPanelComponent); ours go straight after the last of them.</summary>
    private static readonly HashSet<string> lcdIds = new HashSet<string>
    {
        "PanelList", "Content", "Script", "ScriptForegroundColor", "ScriptBackgroundColor", "ShowTextPanel", "Font", "FontSize", "FontColor",
        "alignment", "TextPaddingSlider", "BackgroundColor", "ImageList", "SelectTextures", "ChangeIntervalSlider", "SelectedImageList",
        "RemoveSelectedTextures", "PreserveAspectRatio",
    };

    private static void AddControls(IMyTerminalBlock block, List<IMyTerminalControl> list)
    {
        if (!IsSeat(block)) return;
        int at = list.FindLastIndex(c => c != null && lcdIds.Contains(c.Id));
        if (at < 0) list.AddRange(controls);
        else list.InsertRange(at + 1, controls);
    }

    public static string Describe()
    {
        var s = VdConfig.Current;
        return "Virtual screens: " + (Open ? "on" : "off") + " for this seat. Key " + KeyName() + ", " + s.Distance.ToString("0.00") + " m away (sizes and places: the settings window's Screens tab), camera feeds " + s.CamFps + "/s up to " + s.CamRes + " px, live picture in the Docking Assist " + (s.DockFeed ? "on" : "off") +
               ", camera pictures turned to the seat " + (s.Upright ? "yes" : "no") +
               ", hidden with the game HUD " + (s.HideWithGameHud ? "yes" : "no") + ", filtered chat on the Comms screen " + (s.ShowFilteredChat ? "yes" : "no") + "." +
               (VdApi.Providers.Count > 0 ? " Apps from " + string.Join(", ", VdApi.Providers.Select(p => p.Name)) + "." : "") +
               " /vd [on | off | key <key> | distance <m> | camfps <n> | camres <px> | dockfeed on|off | upright on|off | hidehud on|off | chat on|off | reload]";
    }
}
