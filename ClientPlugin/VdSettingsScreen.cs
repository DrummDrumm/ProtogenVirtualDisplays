using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Sandbox;
using Sandbox.Game.Entities;
using Sandbox.Graphics;
using Sandbox.Graphics.GUI;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Input;
using VRage.Utils;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The settings window: Pulsar's Config button for the plugin, or Ctrl+Alt+V in game. Changes apply at once and are
/// written to VirtualDisplays.ini when it closes. Laid out like the other Protogen Systems plugins' windows: tabs across
/// the top (General, Screens, Layout, Help), Defaults and Close at the bottom.
///
/// Screens and Layout change one seat at a time (picked at the top: any cockpit or seat on your ship, or the default
/// desk every seat starts with). Layout has a preview of the seat's screens on the grid round your eyes: drag a screen to
/// move it, drag its corner (or turn the mouse wheel) to resize it; screens snap to the grid and never overlap.
/// </summary>
internal sealed class VdSettingsScreen : MyGuiScreenBase
{
    private const float RowH = 0.044f, W = 0.94f, H = 0.94f;
    /// <summary>The window's background never goes more see-through than this, whatever the game's UI opacity is.</summary>
    private const float MinBackground = 0.95f;
    private static readonly Vector4 Tint = new Vector4(0.02f, 0.03f, 0.05f, 0.82f);
    private static readonly Vector4 Gold = new Vector4(1f, 0.75f, 0.35f, 1);
    private static readonly string[] Pages = { "General", "Screens", "Layout", "Help" };
    private const int HelpPage = 3, LayoutPage = 2;
    private static VdSettingsScreen open;
    private float y, labelX, controlX, controlW, columnTop;
    private int columnStart;
    /// <summary>The page shown (kept while the game runs, so it opens where you left it).</summary>
    private static int page;
    /// <summary>The seat Screens and Layout change: its entity id, 0 = the default desk, -1 = the seat you sit in.</summary>
    private static long pick = -1;
    /// <summary>The screen picked in the layout preview.</summary>
    private static int selected;
    private string note;

    public static bool IsOpen => open != null;

    public static void Open()
    {
        if (open != null) return;
        try
        {
            VdConfig.Hold = true;
            open = new VdSettingsScreen();
            open.Closed += (s, unloading) => { open = null; VdConfig.Hold = false; VdConfig.Flush(); };
            MyGuiSandbox.AddScreen(open);
        }
        catch (Exception e) { open = null; VdConfig.Hold = false; VdConfig.Flush(); Plugin.Log.Write("can't open the settings window: " + e.Message); }
    }

    /// <summary>Opens it on the Help tab.</summary>
    public static void OpenHelp()
    {
        page = HelpPage;
        Open();
    }

    /// <summary>Ctrl+Alt+V: every frame from Plugin.Update. (Ctrl+Alt+D is Docking Solutions', Ctrl+Alt+/ the SDX2 System Map's.)</summary>
    public static void CheckHotkey()
    {
        var input = MyInput.Static;
        if (input == null || open != null || !input.IsNewKeyPressed(MyKeys.V)) return;
        if (!input.IsAnyCtrlKeyPressed() || !input.IsAnyAltKeyPressed() || input.IsAnyShiftKeyPressed()) return;
        if (MyAPIGateway.Gui?.ChatEntryVisible ?? false) return;
        Open();
    }

    private VdSettingsScreen() : base(new Vector2(0.5f, 0.5f), MyGuiConstants.SCREEN_BACKGROUND_COLOR, new Vector2(W, H), false, null,
        Math.Max(MySandboxGame.Config.UIBkOpacity, MinBackground), Math.Max(MySandboxGame.Config.UIOpacity, MinBackground))
    {
        EnabledBackgroundFade = true;
        CloseButtonEnabled = true;
        RecreateControls(true);
    }

    public override string GetFriendlyName() => "ProtogenVirtualDisplaysSettings";

    private static void Set(Action<VdSettings> change) => VdConfig.Change(change);

    public override void RecreateControls(bool constructor)
    {
        base.RecreateControls(constructor);
        capturing = null;
        preview = null;
        dragging = resizing = false;
        var caption = AddCaption("Protogen Systems - Virtual Displays");
        float top = caption.Position.Y + caption.Size.Y / 2 + 0.02f;

        // ---- tabs
        float tabW = (W - 0.06f) / Pages.Length;
        for (int i = 0; i < Pages.Length; i++)
        {
            int p = i;
            var tab = new MyGuiControlButton(new Vector2(-W / 2 + 0.03f + tabW * i + tabW / 2, top), text: new StringBuilder(Pages[i]),
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP, onButtonClick: b => Guard(() => { page = p; RecreateControls(false); }))
                { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(tabW - 0.006f, 0.04f), Checked = i == page };
            Controls.Add(tab);
            if (i == page)
                Controls.Add(new MyGuiControlPanel(new Vector2(tab.Position.X, top + 0.04f), new Vector2(tabW - 0.006f, 0.005f), Gold,
                    MyGuiConstants.BLANK_TEXTURE, originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP));
        }
        top += 0.065f;

        try
        {
            switch (page)
            {
                case 1: ScreensPage(top); break;
                case LayoutPage: LayoutPageControls(top); break;
                case HelpPage: HelpPageControls(top); break;
                default: GeneralPage(top); break;
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("settings page failed: " + e); }

        // ---- bottom
        float bottom = H / 2 - 0.025f;
        Controls.Add(new MyGuiControlButton(new Vector2(-0.1f, bottom), text: new StringBuilder("Defaults"),
            toolTip: "Every setting on the General tab and the default desk back to their defaults. Each seat's own screens are kept.",
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_BOTTOM,
            onButtonClick: b => Guard(() => { VdConfig.ResetDefaults(); note = "Settings back to their defaults."; RecreateControls(false); }))
            { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(0.15f, 0.042f) });
        Controls.Add(new MyGuiControlButton(new Vector2(0.1f, bottom), text: new StringBuilder("Close"),
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_BOTTOM, onButtonClick: b => CloseScreen())
            { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(0.15f, 0.042f) });
        string foot = note ?? (page == LayoutPage
            ? "Drag a screen to move it, its corner or the wheel to resize it, arrows to nudge. Screens snap and never overlap."
            : "Changes apply at once. Ctrl+Alt+V opens this window in game.");
        note = null;
        Controls.Add(new MyGuiControlLabel(new Vector2(0, bottom - 0.052f), text: foot,
            textScale: 0.7f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_BOTTOM) { ColorMask = new Vector4(0.7f, 0.7f, 0.7f, 1) });
    }

    // ------------------------------------------------------------------ pages

    private void GeneralPage(float top)
    {
        var s = VdConfig.Current;
        Column(-0.44f, -0.2f, 0.21f, top);   // the two panels keep a gap between them (each reaches 0.012 past its column)
        Section("VIRTUAL SCREENS");
        KeyRow("On / off key", "Switches the virtual screens of the seat you sit in on and off. Click, then press the key with any Ctrl / Alt / Shift. " +
            "Backspace or Delete = no key (the toolbar action and /vd still work), Esc = keep it. The key still does its normal job in the game too, so pick a free one (/vd key).");
        Slider("Distance from your eyes", s.Distance, 0.4f, 2.5f, v => Set(x => x.Distance = Round(v, 0.05f)),
            v => Round(v, 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + " m",
            "How far the screens hang from your eyes in seats without their own distance (/vd distance). The screens keep the angle they cover, so nearer screens are smaller.");
        Check("Click screens with the mouse", "Hold the mouse cursor key and click a screen: its buttons, a camera group screen's hotbar slot, a camera's " +
            "mark above it, or its picture (left: next camera, right: the one before). Let go to return to the game.",
            s.CursorKeys.Length > 0, v => Set(x => x.CursorKeys = v ? "Ctrl+Alt" : ""));
        CursorKeyRow();
        Check("Hide with the game's HUD", "The screens go when you hide the HUD (Tab) or use the minimal HUD (/vd hidehud).",
            s.HideWithGameHud, v => Set(x => x.HideWithGameHud = v));
        Check("Show filtered chat on screens", "The Comms screen also shows chat that a chat filter plugin hid from the game's chat (/vd chat).",
            s.ShowFilteredChat, v => Set(x => x.ShowFilteredChat = v));

        Section("CAMERA FEEDS");
        Slider("Pictures a second", s.CamFps, 1, 60, v => Set(x => x.CamFps = (int)Math.Round(v)),
            v => Math.Round(v).ToString("0", CultureInfo.InvariantCulture) + " /s",
            "How often the camera screens are redrawn. All feeds share one render a frame, so more screens don't cost more; a lower number saves frame rate (/vd camfps).");
        var heights = new List<int> { 270, 360, 540, 720, 900, 1080 };
        if (!heights.Contains(s.CamRes)) { heights.Add(s.CamRes); heights.Sort(); }
        Combo("Picture sharpness", "The largest picture height in pixels. Lower is softer and cheaper (/vd camres).",
            heights.Select(h => h + " px").ToList(), heights.IndexOf(s.CamRes), i => Set(x => x.CamRes = heights[i]));
        Check("Live picture in the Docking Assist", "The Docking Assist on a virtual screen shows the live dock camera in its view box " +
            "(off = the drawn view only, no rendering cost) (/vd dockfeed).", s.DockFeed, v => Set(x => x.DockFeed = v));
        Check("Turn pictures to your seat", "A camera block's picture is rotated so that up in your seat is up in the picture, " +
            "however the camera is mounted (off = the camera's own way up) (/vd upright). The dock camera always is.",
            s.Upright, v => Set(x => x.Upright = v));
        EndColumn();

        Column(0.045f, 0.215f, 0.22f, top);
        Section("WORKS WITH");
        Status("Docking Solutions", DockingLink.Ready ? "Loaded: Docking Assist, dock camera" : "Not loaded (no dock apps)");
        Status("Target View", TargetViewLink.Present ? "Loaded: target camera" : "Not seen yet");
        Status("Camera Overlays", VdApi.CameraOverlay != null ? "Loaded: overlay on camera screens" : "Not loaded (plain frame)");
        bool map = VdApi.Providers.Any(p => p.Name == "SDX2 System Map"), dc = VdApi.Providers.Any(p => p.Name == "Protogen Systems Damage Control");
        Status("SDX2 System Map", map ? "Loaded: map, route, route info" : "Not loaded (no map apps)");
        Status("Damage Control", dc ? "Loaded: hull, log, views 1-4" : "Not loaded (no damage apps)");
        var others = VdApi.Providers.Select(p => p.Name).Where(n => n != "SDX2 System Map" && n != "Protogen Systems Damage Control").ToList();
        Status("Other app plugins", others.Count > 0 ? Short(string.Join(", ", others), 34) : "None");
        Note("Screens and Layout set each seat's own screens.");
        EndColumn();
    }

    private void ScreensPage(float top)
    {
        var seat = Target(out var seats);
        var d = Desk.DeskFor(seat);
        Column(-0.44f, -0.22f, 0.23f, top);
        Section("SEAT");
        SeatPicker(seats, seat);
        if (seat != null)
        {
            Check("Screens on in this seat", "On: the screens come up whenever you sit here in first person (the on / off key, the toolbar action, /vd on).",
                d.On, v => Desk.Change(seat, x => x.On = v));
            Slider("Distance in this seat", Math.Max(Desk.MinDistance, Math.Min(Desk.MaxDistance, d.DistanceOrDefault)), Desk.MinDistance, Desk.MaxDistance,
                v => Desk.Change(seat, x => x.Distance = Round(v, 0.05f)), v => Round(v, 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + " m",
                "How far this seat's screens hang from your eyes. Lower it if a cockpit's walls or windows cover them.");
            Slider("Background", d.Opacity, 0, 100, v => Desk.Change(seat, x => x.Opacity = (int)(Math.Round(v / 5) * 5)),
                v => { int o = (int)(Math.Round(v / 5) * 5); return o == 0 ? "None" : o + "%"; },
                "How solid the screens' backgrounds are: 100% like a real screen, 0% for none (the apps float).");
            OwnRow(seat);
        }
        else
            Note("Every seat starts with this desk until you change it.");
        EndColumn();

        Column(0.045f, 0.145f, 0.3f, top);
        Section("APPS (" + d.Count + (d.Count == 1 ? " SCREEN)" : " SCREENS)"));
        var apps = Desk.Apps(seat);
        for (int i = 0; i < d.Count; i++)
        {
            int slot = i;
            AppRow("Screen " + (i + 1), apps, d.Apps[i], key => Desk.SetApp(seat, slot, key));
        }
        Note("Add, remove and place screens on the Layout tab.");
        if (seat == null) Note("Cameras and [VD] tags: pick a seat on your ship.");
        EndColumn();
    }

    /// <summary>The seat's own settings or the default desk, and a button to go back to the default.</summary>
    private void OwnRow(MyCockpit seat)
    {
        bool own = Desk.HasOwn(seat);
        Label(own ? "Has its own screens" : "Shows the default desk", own ? "This seat keeps its own apps and layout." :
            "Changing anything here gives this seat its own screens, starting from the default desk.");
        if (!own) { y += RowH; return; }
        // the button on its own row across the column: beside the label it covered it where the control column is narrow
        y += RowH * 0.8f;
        Button("Use the default desk", "Forgets this seat's own apps and layout: it shows the default desk again.", () =>
        {
            Desk.Forget(seat);
            note = "This seat shows the default desk again.";
            RecreateControls(false);
        }, labelled: false);
        y += RowH;
    }

    // ------------------------------------------------------------------ the layout editor

    /// <summary>The preview box, from the window's middle (normalized): x, y, width, height.</summary>
    private Vector4? preview;
    /// <summary>The layout being edited: saved when a drag ends.</summary>
    private List<ScreenPlace> work;
    private MyCockpit editSeat;
    private List<string> workApps;
    private Dictionary<string, string> appNames;
    private bool dragging, resizing;
    private int grabX, grabY;
    /// <summary>The box in screen pixels, and one grid cell's size, from the last frame drawn.</summary>
    private RectangleF boxPx;
    private float cellPx;
    private readonly VdCanvas canvas = new VdCanvas();

    private void LayoutPageControls(float top)
    {
        var seat = Target(out var seats);
        var d = Desk.DeskFor(seat);
        editSeat = seat;
        work = d.Layout.ToList();
        workApps = d.Apps.ToList();
        appNames = Desk.Apps(seat).ToDictionary(a => a.Key, a => a.Label, StringComparer.OrdinalIgnoreCase);
        if (selected >= work.Count) selected = work.Count - 1;

        // the seat picker over the preview
        Column(-0.44f, -0.3f, 0.3f, top);
        SeatPicker(seats, seat);
        float boxTop = y - 0.006f, boxH = H / 2 - 0.1f - boxTop;
        preview = new Vector4(-0.44f, boxTop, 0.52f, boxH);

        // the picked screen
        Column(0.11f, 0.2f, 0.24f, top);
        if (selected >= 0 && selected < work.Count)
        {
            var p = work[selected];
            Section("SCREEN " + (selected + 1));
            int slot = selected;
            AppRow("App", Desk.Apps(seat), workApps[slot], key => { Desk.SetApp(seat, slot, key); RecreateControls(false); }, wide: true);
            var shapes = new[] { ScreenShape.Square, ScreenShape.Wide, ScreenShape.Classic };
            Combo("Shape", "The game's own LCD shapes: Square like the LCD Panel, Wide like the Wide LCD, and 4:3 like the camera feeds. " +
                "Apps and scripts made for those screens fit without stretching.",
                shapes.Select(DeskLayout.ShapeName).ToList(), Array.IndexOf(shapes, p.Shape), i => Reshape(shapes[i]));
            Label("Size", "Each step adds one size unit (3 grid cells high).");
            Controls.Add(new MyGuiControlLabel(new Vector2(controlX, y), text: "Step " + p.K + " of " + DeskLayout.MaxK + ", " + p.AngleW.ToString("0") + "° wide",
                textScale: 0.7f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER) { ColorMask = new Vector4(0.8f, 0.8f, 0.8f, 1) });
            y += RowH * 0.8f;
            HalfButtons("Smaller", "One size step smaller (mouse wheel down).", () => Resize(-1),
                        "Bigger", "One size step bigger, if there's room (mouse wheel up).", () => Resize(1));
            Label("Where", null);
            Controls.Add(new MyGuiControlLabel(new Vector2(controlX, y), text: DeskLayout.Where(p), textScale: 0.7f,
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER) { ColorMask = new Vector4(0.8f, 0.8f, 0.8f, 1) });
            y += RowH * 0.8f;
            Button("Remove screen", work.Count > 1 ? "Takes this screen away; the ones after it move up a number, with their apps." : "A seat keeps at least one screen.", () =>
            {
                if (work.Count <= 1) { note = "A seat keeps at least one screen."; RecreateControls(false); return; }
                Desk.Change(seat, x => x.Remove(slot));
                selected = Math.Max(0, slot - 1);
                RecreateControls(false);
            }, labelled: false);
            y += RowH;
        }
        Section("LAYOUT");
        Button("Add screen", work.Count < Desk.Slots ? "A new 4:3 screen wherever there's room, as near straight ahead as it can go." : "Up to " + Desk.Slots + " screens.", () =>
        {
            if (work.Count >= Desk.Slots) { note = "A seat has up to " + Desk.Slots + " screens."; RecreateControls(false); return; }
            var place = DeskLayout.FreePlace(work, 3, ScreenShape.Classic) ?? DeskLayout.FreePlace(work, 2, ScreenShape.Classic) ?? DeskLayout.FreePlace(work, 1, ScreenShape.Square);
            if (place == null) { note = "No room left on the grid: make a screen smaller first."; RecreateControls(false); return; }
            work.Add(place.Value);
            Save();
            selected = work.Count - 1;
            RecreateControls(false);
        }, labelled: false);
        y += RowH;
        HalfButtons("Sides", "Ready-made: left, right, far left, far right, overhead, low centre, keeping the forward view clear.", () =>
            { Desk.Change(seat, x => x.UsePreset(false)); RecreateControls(false); },
            "Centre", "Ready-made: a row straight ahead (two rows of three for six).", () =>
            { Desk.Change(seat, x => x.UsePreset(true)); RecreateControls(false); });
        if (seat != null) OwnRow(seat);
        EndColumn();
    }

    /// <summary>Saves the layout being edited for the seat picked.</summary>
    private void Save()
    {
        var copy = work.ToList();
        Desk.Change(editSeat, d => d.Layout = copy);
    }

    private void Reshape(ScreenShape shape)
    {
        if (selected < 0 || selected >= work.Count) return;
        var p = work[selected];
        for (int k = p.K; k >= DeskLayout.MinK; k--)
        {
            var c = new ScreenPlace(p.X, p.Y, k, shape);
            // a wider shape keeps its centre where it can
            var mid = new ScreenPlace(p.X + (p.CellsW - c.CellsW) / 2, p.Y, k, shape);
            if (DeskLayout.Fits(work, mid, selected)) { work[selected] = mid; Save(); RecreateControls(false); return; }
            if (DeskLayout.Fits(work, c, selected)) { work[selected] = c; Save(); RecreateControls(false); return; }
        }
        note = "No room for that shape here: move the screen or make room first.";
        RecreateControls(false);
    }

    private void Resize(int step)
    {
        if (selected < 0 || selected >= work.Count) return;
        var p = work[selected];
        var c = new ScreenPlace(p.X, p.Y, p.K + step, p.Shape);
        if (!DeskLayout.Fits(work, c, selected))
        {
            // growing from the centre, or up and left, when the bottom right is taken
            var mid = new ScreenPlace(p.X - (c.CellsW - p.CellsW) / 2, p.Y - (c.CellsH - p.CellsH) / 2, c.K, p.Shape);
            var back = new ScreenPlace(p.X - (c.CellsW - p.CellsW), p.Y - (c.CellsH - p.CellsH), c.K, p.Shape);
            c = DeskLayout.Fits(work, mid, selected) ? mid : back;
        }
        if (!DeskLayout.Fits(work, c, selected))
        {
            note = step > 0 ? (p.K >= DeskLayout.MaxK ? "That's the largest size." : "No room to grow there.") : "That's the smallest size.";
            RecreateControls(false);
            return;
        }
        work[selected] = c;
        Save();
        RecreateControls(false);
    }

    private void Nudge(int dx, int dy)
    {
        if (selected < 0 || selected >= work.Count) return;
        var p = work[selected];
        var c = new ScreenPlace(p.X + dx, p.Y + dy, p.K, p.Shape);
        if (!DeskLayout.Fits(work, c, selected)) return;
        work[selected] = c;
        Save();
        RecreateControls(false);
    }

    /// <summary>The mouse over the preview, in grid cells (fractions kept).</summary>
    private bool MouseCell(out float gx, out float gy)
    {
        var m = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(MyGuiManager.MouseCursorPosition);
        gx = gy = 0;
        if (cellPx <= 0) return false;
        gx = (m.X - boxPx.X) / cellPx + DeskLayout.MinX;
        gy = (m.Y - boxPx.Y) / cellPx + DeskLayout.MinY;
        return m.X >= boxPx.X && m.X <= boxPx.X + boxPx.Width && m.Y >= boxPx.Y && m.Y <= boxPx.Y + boxPx.Height;
    }

    /// <summary>The preview's mouse and keys; true when it used the input.</summary>
    private bool LayoutInput()
    {
        if (page != LayoutPage || work == null || preview == null) return false;
        var input = MyInput.Static;
        bool inside = MouseCell(out float gx, out float gy);
        if (dragging || resizing)
        {
            if (input.IsLeftMousePressed())
            {
                var p = work[selected];
                if (dragging)
                {
                    int nx = (int)Math.Floor(gx) - grabX, ny = (int)Math.Floor(gy) - grabY;
                    var c = new ScreenPlace(nx, ny, p.K, p.Shape);
                    if (DeskLayout.Fits(work, c, selected)) work[selected] = c;
                    else if (DeskLayout.Fits(work, c = new ScreenPlace(nx, p.Y, p.K, p.Shape), selected)) work[selected] = c;
                    else if (DeskLayout.Fits(work, c = new ScreenPlace(p.X, ny, p.K, p.Shape), selected)) work[selected] = c;
                }
                else
                {
                    float kw = (gx - p.X) / DeskLayout.ShapeW(p.Shape), kh = (gy - p.Y) / 3f;
                    int k = Math.Max(DeskLayout.MinK, Math.Min(DeskLayout.MaxK, (int)Math.Round(Math.Max(kw, kh))));
                    if (k != p.K)
                    {
                        var c = new ScreenPlace(p.X, p.Y, k, p.Shape);
                        if (DeskLayout.Fits(work, c, selected)) work[selected] = c;
                    }
                }
                return true;
            }
            dragging = resizing = false;
            Save();
            RecreateControls(false);
            return true;
        }
        if (inside && input.IsNewLeftMousePressed())
        {
            // the picked screen's corner handle first, then any screen under the mouse
            if (selected >= 0 && selected < work.Count)
            {
                var p = work[selected];
                if (Math.Abs(gx - (p.X + p.CellsW)) < 1.2f && Math.Abs(gy - (p.Y + p.CellsH)) < 1.2f) { resizing = true; return true; }
            }
            for (int i = work.Count - 1; i >= 0; i--)
            {
                var p = work[i];
                if (gx < p.X || gx >= p.X + p.CellsW || gy < p.Y || gy >= p.Y + p.CellsH) continue;
                bool changed = selected != i;
                selected = i;
                grabX = (int)Math.Floor(gx) - p.X; grabY = (int)Math.Floor(gy) - p.Y;
                if (changed) RecreateControls(false);
                dragging = true;
                return true;
            }
            return true;
        }
        if (inside)
        {
            int wheel = input.DeltaMouseScrollWheelValue();
            if (wheel != 0 && selected >= 0) { Resize(wheel > 0 ? 1 : -1); return true; }
        }
        if (selected >= 0 && !(FocusedControl is MyGuiControlCombobox))
        {
            if (input.IsNewKeyPressed(MyKeys.Left)) { Nudge(-1, 0); return true; }
            if (input.IsNewKeyPressed(MyKeys.Right)) { Nudge(1, 0); return true; }
            if (input.IsNewKeyPressed(MyKeys.Up)) { Nudge(0, -1); return true; }
            if (input.IsNewKeyPressed(MyKeys.Down)) { Nudge(0, 1); return true; }
        }
        return false;
    }

    public override bool Draw()
    {
        if (!base.Draw()) return false;
        if (preview is Vector4 pv && work != null)
        {
            try { DrawPreview(pv); }
            catch (Exception e) { preview = null; Plugin.Log.Throttled("layout preview failed: " + e.Message); }
        }
        return true;
    }

    /// <summary>The seat's screens on the grid round your eyes, with your view's edges and straight ahead.</summary>
    private void DrawPreview(Vector4 pv)
    {
        var tl = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(GetPosition() + new Vector2(pv.X, pv.Y));
        var br = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(GetPosition() + new Vector2(pv.X + pv.Z, pv.Y + pv.W));
        float bw = br.X - tl.X, bh = br.Y - tl.Y;
        int cols = DeskLayout.MaxX - DeskLayout.MinX, rows = DeskLayout.MaxY - DeskLayout.MinY;
        float cell = (float)Math.Floor(Math.Min(bw / cols, bh / rows));
        if (cell < 2) return;
        float gw = cell * cols, gh = cell * rows, ox = (float)Math.Round(tl.X + (bw - gw) / 2), oy = (float)Math.Round(tl.Y + (bh - gh) / 2);
        boxPx = new RectangleF(ox, oy, gw, gh);
        cellPx = cell;
        float u = MyGuiManager.GetSafeFullscreenRectangle().Height / 1080f;
        float line = Math.Max(1, (float)Math.Round(u));

        var c = canvas;
        c.Clear();
        c.Rect(tl.X, tl.Y, bw, bh, new Color(0, 0, 0, 170));
        var faint = new Color(255, 255, 255, 14);
        var strong = new Color(255, 255, 255, 34);
        for (int i = 0; i <= cols; i++) c.Rect(ox + i * cell, oy, line, gh, (i + DeskLayout.MinX) % 4 == 0 ? strong : faint);
        for (int j = 0; j <= rows; j++) c.Rect(ox, oy + j * cell, gw, line, (j + DeskLayout.MinY) % 4 == 0 ? strong : faint);
        float cx = ox - DeskLayout.MinX * cell, cy = oy - DeskLayout.MinY * cell;
        var axis = new Color(255, 190, 90, 90);
        c.Rect(cx, oy, line * 2, gh, axis);
        c.Rect(ox, cy, gw, line * 2, axis);

        // your view without turning your head: the camera's field of view
        var cam = Sandbox.Game.World.MySector.MainCamera;
        var full = MyGuiManager.GetFullscreenRectangle();
        double fov = cam != null && cam.FovWithZoom > 0.1f ? cam.FovWithZoom : MathHelper.ToRadians(70);
        double aspect = full.Height > 0 ? (double)full.Width / full.Height : 16.0 / 9;
        float hv = (float)(MathHelper.ToDegrees(fov / 2) / DeskLayout.Cell), hh = (float)(MathHelper.ToDegrees(Math.Atan(Math.Tan(fov / 2) * aspect)) / DeskLayout.Cell);
        float vx0 = Math.Max(ox, cx - hh * cell), vx1 = Math.Min(ox + gw, cx + hh * cell), vy0 = Math.Max(oy, cy - hv * cell), vy1 = Math.Min(oy + gh, cy + hv * cell);
        var view = new Color(120, 200, 255, 110);
        c.Rect(vx0, vy0, vx1 - vx0, line * 2, view); c.Rect(vx0, vy1 - line * 2, vx1 - vx0, line * 2, view);
        c.Rect(vx0, vy0, line * 2, vy1 - vy0, view); c.Rect(vx1 - line * 2, vy0, line * 2, vy1 - vy0, view);

        for (int i = 0; i < work.Count; i++)
        {
            var p = work[i];
            bool sel = i == selected;
            float x = ox + (p.X - DeskLayout.MinX) * cell, yy = oy + (p.Y - DeskLayout.MinY) * cell, w = p.CellsW * cell, h = p.CellsH * cell;
            c.Rect(x, yy, w, h, sel ? new Color(70, 52, 20, 235) : new Color(34, 40, 48, 235));
            var edge = sel ? new Color(255, 191, 90) : new Color(150, 160, 170, 200);
            float e = sel ? line * 2 : line;
            c.Rect(x, yy, w, e, edge); c.Rect(x, yy + h - e, w, e, edge); c.Rect(x, yy, e, h, edge); c.Rect(x + w - e, yy, e, h, edge);
            float px = Math.Max(10 * u, Math.Min(26 * u, h * 0.22f));
            c.Text((i + 1).ToString(), x + w / 2, yy + h / 2 - px * 1.1f, px * 1.2f, sel ? new Color(255, 210, 140) : new Color(220, 225, 230), ProtogenVirtualDisplays.Align.Center, false);
            string app = i < workApps.Count ? workApps[i] : "";
            string name = app.Length == 0 ? "no app" : appNames != null && appNames.TryGetValue(app, out var n) ? n : app;
            int chars = Math.Max(4, (int)(w / (px * 0.42f)));
            int dash = name.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0 && dash <= 10)
            {
                // "WEAPONS - Weapon status": the group small, the name under it
                c.Text(Short(name.Substring(0, dash), chars + 2), x + w / 2, yy + h / 2 + px * 0.15f, px * 0.5f, new Color(255, 191, 90, 200), ProtogenVirtualDisplays.Align.Center, false);
                c.Text(Short(name.Substring(dash + 3), chars), x + w / 2, yy + h / 2 + px * 0.7f, px * 0.62f, new Color(200, 205, 210, 220), ProtogenVirtualDisplays.Align.Center, false);
            }
            else c.Text(Short(name, chars), x + w / 2, yy + h / 2 + px * 0.2f, px * 0.62f, new Color(200, 205, 210, 220), ProtogenVirtualDisplays.Align.Center, false);
            c.Text(DeskLayout.ShapeName(p.Shape).Split(' ').Last(), x + 4 * u, yy + h - px * 0.7f - 3 * u, px * 0.5f, new Color(170, 175, 180, 200), ProtogenVirtualDisplays.Align.Left, false);
            if (sel)
            {
                float hs = Math.Max(6 * u, cell * 0.9f);
                c.Rect(x + w - hs, yy + h - hs, hs, hs, new Color(255, 191, 90));
            }
        }
        // the guides' names go over the screens (on a dark tag, so they read on top of one): "your view" just above its box,
        // inside the grid when the box reaches the top
        GuideTag("ahead", cx + 4 * u, oy + 4 * u, 14 * u, new Color(255, 190, 90, 200), u);
        float tagY = vy0 - 19 * u >= oy ? vy0 - 19 * u : vy0 + 4 * u;
        GuideTag("your view", vx0 + 4 * u, tagY, 13 * u, new Color(120, 200, 255, 210), u);
        c.Replay(0, 0);
    }

    private void GuideTag(string text, float x, float y, float px, Color colour, float u)
    {
        canvas.Rect(x - 3 * u, y - 1 * u, text.Length * px * 0.62f + 6 * u, px * 1.3f, new Color(0, 0, 0, 200));
        canvas.Text(text, x, y, px, colour, ProtogenVirtualDisplays.Align.Left, false);
    }

    // ------------------------------------------------------------------ the seat picked

    /// <summary>The seat Screens and Layout change (null: the default desk), and the seats on your ship to pick from.</summary>
    private static MyCockpit Target(out List<MyCockpit> seats)
    {
        var here = MyAPIGateway.Session == null ? null : Desk.Seat();
        seats = here == null ? new List<MyCockpit>() : Desk.SeatsOn(here);
        if (pick == 0) return null;
        if (pick > 0) { var s = seats.FirstOrDefault(c => c.EntityId == pick); if (s != null) return s; }
        return here;
    }

    private void SeatPicker(List<MyCockpit> seats, MyCockpit seat)
    {
        var names = new List<string> { "Seats not set yet (default)" };
        foreach (var c in seats)
        {
            string n = Short(c.DisplayNameText ?? c.DefinitionDisplayNameText, 20);   // room for "(you're here)" in the narrower Screens tab
            if (c == seats[0]) n += " (you're here)";
            else if (!Desk.HasOwn(c)) n += " (default)";
            names.Add(n);
        }
        int at = seat == null ? 0 : seats.IndexOf(seat) + 1;
        Combo("Seat", "The seat whose screens you change: any cockpit, seat or remote control on your ship (and on anything joined to it by rotors, pistons or hinges). " +
            "Seats not set yet: the default desk every seat shows until you change it. Each seat keeps its own apps, layout, distance and background.",
            names, at, i =>
            {
                pick = i == 0 ? 0 : seats[i - 1].EntityId;
                selected = 0;
                RecreateControls(false);
            });
        if (seats.Count == 0) Note("Sit in a seat to change your ship's own seats.");
    }

    // ------------------------------------------------------------------ the key row

    /// <summary>The key row waiting for a key press (null: none).</summary>
    private MyGuiControlButton capturing;

    private static string KeyText(string k) => string.IsNullOrWhiteSpace(k) ? "None" : k;

    /// <summary>Waiting for the shared mouse cursor's new binding.</summary>
    private bool binding;

    private void CursorKeyRow()
    {
        const string tip = "Held for the mouse cursor; shared by all the Protogen plugins. Click, then press a key, a side mouse button, " +
            "or hold modifiers and let go. Esc keeps it, Delete puts Ctrl+Alt back.";
        Label("Mouse cursor key", tip);
        Controls.Add(new MyGuiControlButton(new Vector2(controlX, y), text: new StringBuilder(binding ? "Press, then let go..." : SharedCursor.Binding),
            toolTip: tip, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER,
            onButtonClick: _ => Guard(() => { binding = true; SharedCursor.BeginCapture(); RecreateControls(false); }))
            { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(controlW, 0.036f) });
        y += RowH;
    }

    private void KeyRow(string text, string tip)
    {
        Label(text, tip);
        MyGuiControlButton b = null;
        b = new MyGuiControlButton(new Vector2(controlX, y), text: new StringBuilder(KeyText(VdConfig.Current.Key)), toolTip: tip,
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER, onButtonClick: _ => Guard(() =>
            {
                capturing = b;
                b.Text = "Press a key...";
            }))
            { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(controlW, 0.036f) };
        Controls.Add(b);
        y += RowH;
        string warn = HotKey.Parse(VdConfig.Current.Key)?.Warning();
        if (warn != null) Note("! " + warn, new Vector4(1f, 0.55f, 0.3f, 1));
    }

    /// <summary>Keys that can be bound: everything but the mouse buttons, the modifiers themselves, Windows and Escape.</summary>
    private static readonly MyKeys[] Bindable = Enum.GetValues(typeof(MyKeys)).Cast<MyKeys>().Distinct()
        .Where(k => (byte)k > 7 && k != MyKeys.Escape && k != MyKeys.Shift && k != MyKeys.Control && k != MyKeys.Alt
                    && k != MyKeys.LeftShift && k != MyKeys.RightShift && k != MyKeys.LeftControl && k != MyKeys.RightControl
                    && k != MyKeys.LeftAlt && k != MyKeys.RightAlt && k != MyKeys.LeftWindows && k != MyKeys.RightWindows)
        .ToArray();

    public override void HandleInput(bool receivedFocusInThisUpdate)
    {
        if (binding)
        {
            Guard(() => { if (SharedCursor.Capture(MyInput.Static)) { binding = false; RecreateControls(false); } });
            return;
        }
        if (capturing != null)
        {
            var input = MyInput.Static;
            if (input.IsNewKeyPressed(MyKeys.Escape))
            {
                capturing.Text = KeyText(VdConfig.Current.Key);
                capturing = null;
                return; // Esc keeps the key and doesn't close the window
            }
            string key = null;
            if (input.IsNewKeyPressed(MyKeys.Back) || input.IsNewKeyPressed(MyKeys.Delete)) key = "";
            else
                foreach (var k in Bindable)
                    if (input.IsNewKeyPressed(k))
                    {
                        key = new HotKey(input.IsAnyCtrlKeyPressed(), input.IsAnyAltKeyPressed(), input.IsAnyShiftKeyPressed(), k.ToString()).ToString();
                        break;
                    }
            if (key != null)
            {
                Set(x => x.Key = key);
                capturing = null;
                RecreateControls(false); // the warning line comes and goes
            }
            return;
        }
        bool used = false;
        try { used = LayoutInput(); }
        catch (Exception e) { dragging = resizing = false; Plugin.Log.Throttled("layout editor failed: " + e.Message); }
        if (used) return;
        base.HandleInput(receivedFocusInThisUpdate);
    }

    // ------------------------------------------------------------------ help

    /// <summary>The Help tab: the topics in a scrolling box.</summary>
    private void HelpPageControls(float top)
    {
        float bottom = H / 2 - 0.025f - 0.075f;
        var box = new MyGuiControlMultilineText(new Vector2(-W / 2 + 0.03f, top), new Vector2(W - 0.06f, bottom - top), textScale: 0.75f,
            textAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP, drawScrollbarV: true, drawScrollbarH: false,
            textBoxAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP);
        box.OriginAlign = MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP;
        Controls.Add(new MyGuiControlPanel(new Vector2(-W / 2 + 0.02f, top - 0.01f), new Vector2(W - 0.04f, bottom - top + 0.02f), Tint, MyGuiConstants.BLANK_TEXTURE,
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP));
        var body = new Vector4(0.9f, 0.9f, 0.9f, 1);
        bool first = true;
        foreach (var (title, text) in VdHelp.Topics)
        {
            if (!first) box.AppendLine();
            first = false;
            box.AppendText(title, "White", 0.8f, Gold);
            box.AppendLine();
            foreach (var line in text.Split('\n'))
            {
                box.AppendText(line, "Blue", 0.72f, body);
                box.AppendLine();
            }
        }
        Controls.Add(box);
    }

    // ------------------------------------------------------------------ rows

    private void Column(float label, float control, float width, float top)
    {
        labelX = label; controlX = control; controlW = width; y = top; columnTop = top; columnStart = Controls.Count;
    }

    /// <summary>A dark panel behind the column just laid out, so its text reads on a bright screen.</summary>
    private void EndColumn()
    {
        float x0 = labelX - 0.012f, x1 = controlX + controlW + 0.012f, y0 = columnTop - 0.012f, y1 = y - RowH * 0.35f;
        Controls.Add(new MyGuiControlPanel(new Vector2(x0, y0), new Vector2(x1 - x0, y1 - y0), Tint, MyGuiConstants.BLANK_TEXTURE,
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP), columnStart);
    }

    private static void Guard(Action a)
    {
        try { a(); } catch (Exception e) { Plugin.Log.Throttled("setting failed: " + e.Message); }
    }

    private void Section(string title)
    {
        y += 0.012f;
        Controls.Add(new MyGuiControlLabel(new Vector2(labelX, y), text: title, textScale: 0.75f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER)
            { ColorMask = Gold });
        var sep = new MyGuiControlSeparatorList();
        sep.AddHorizontal(new Vector2(labelX, y + 0.018f), controlX + controlW - labelX);
        Controls.Add(sep);
        y += RowH * 0.8f;
    }

    private void Label(string text, string tip)
    {
        var l = new MyGuiControlLabel(new Vector2(labelX + 0.01f, y), text: text, textScale: 0.75f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER);
        if (tip != null) l.SetToolTip(tip);
        Controls.Add(l);
    }

    /// <summary>A small note across the column, wrapped onto more lines when it's wider than the column.</summary>
    private void Note(string text, Vector4? colour = null)
    {
        const float scale = 0.65f;
        float maxW = (controlX + controlW - labelX - 0.01f) * 0.97f;
        foreach (var line in Wrap(text, maxW, scale * VRage.Game.Localization.MyLanguage.Instance.LanguageTextScale))
        {
            Controls.Add(new MyGuiControlLabel(new Vector2(labelX + 0.01f, y - 0.008f), text: line, textScale: scale,
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER) { ColorMask = colour ?? new Vector4(0.7f, 0.7f, 0.7f, 1) });
            y += RowH * 0.55f;
        }
    }

    /// <summary>Splits text at spaces into lines no wider than maxW (screen units) in the labels' font.</summary>
    private static List<string> Wrap(string text, float maxW, float scale)
    {
        var lines = new List<string>();
        var sb = new StringBuilder();
        var probe = new StringBuilder();
        foreach (var word in text.Split(' '))
        {
            probe.Clear().Append(sb);
            if (probe.Length > 0) probe.Append(' ');
            probe.Append(word);
            if (sb.Length > 0 && MyGuiManager.MeasureString("Blue", probe, scale).X > maxW)
            {
                lines.Add(sb.ToString());
                sb.Clear().Append(word);
            }
            else sb.Clear().Append(probe);
        }
        if (sb.Length > 0) lines.Add(sb.ToString());
        return lines;
    }

    private void Status(string text, string value)
    {
        Label(text, null);
        Controls.Add(new MyGuiControlLabel(new Vector2(controlX, y), text: value, textScale: 0.7f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER)
            { ColorMask = new Vector4(0.8f, 0.8f, 0.8f, 1) });
        y += RowH * 0.8f;
    }

    /// <summary>A button in the control column (labelled: false spans the whole column); the caller moves y on.</summary>
    private void Button(string text, string tip, Action click, bool labelled = true)
    {
        float x = labelled ? controlX : labelX + 0.01f, w = labelled ? controlW : controlX + controlW - labelX - 0.01f;
        Controls.Add(new MyGuiControlButton(new Vector2(x, y), text: new StringBuilder(text), toolTip: tip,
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER, onButtonClick: _ => Guard(click))
            { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(w, 0.036f) });
    }

    /// <summary>Two buttons side by side across the whole column.</summary>
    private void HalfButtons(string a, string tipA, Action clickA, string b, string tipB, Action clickB)
    {
        float x = labelX + 0.01f, w = (controlX + controlW - x - 0.006f) / 2;
        Controls.Add(new MyGuiControlButton(new Vector2(x, y), text: new StringBuilder(a), toolTip: tipA,
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER, onButtonClick: _ => Guard(clickA))
            { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(w, 0.036f) });
        Controls.Add(new MyGuiControlButton(new Vector2(x + w + 0.006f, y), text: new StringBuilder(b), toolTip: tipB,
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER, onButtonClick: _ => Guard(clickB))
            { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(w, 0.036f) });
        y += RowH;
    }

    private void Check(string text, string tip, bool value, Action<bool> set)
    {
        Label(text, tip);
        var c = new MyGuiControlCheckbox(new Vector2(controlX, y), toolTip: tip, isChecked: value, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER);
        c.IsCheckedChanged += cb => Guard(() => set(cb.IsChecked));
        Controls.Add(c);
        y += RowH;
    }

    private void Slider(string text, float value, float min, float max, Action<float> set, Func<float, string> show, string tip)
    {
        Label(text, tip);
        float w = controlW - 0.06f;
        var sl = new MyGuiControlSlider(new Vector2(controlX, y), min, max, w, value, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER);
        sl.Value = value;
        if (tip != null) sl.SetToolTip(tip);
        var v = new MyGuiControlLabel(new Vector2(controlX + w + 0.008f, y), text: show(value), textScale: 0.75f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER);
        sl.ValueChanged += x => { v.Text = show(x.Value); Guard(() => set(x.Value)); };
        Controls.Add(sl); Controls.Add(v);
        y += RowH;
    }

    /// <param name="wide">The label on its own line and the box across the whole column (long names such as app names).</param>
    /// <param name="fit">Long entries shrink to fit the box instead of being cut off.</param>
    private void Combo(string text, string tip, IList<string> items, int selectedItem, Action<int> set, bool wide = false, bool fit = false)
    {
        Label(text, tip);
        float cx = controlX, cw = controlW;
        if (wide)
        {
            y += RowH * 0.75f;
            cx = labelX + 0.01f; cw = controlX + controlW - cx;
        }
        var c = new MyGuiControlCombobox(new Vector2(cx, y), new Vector2(cw, 0.04f), toolTip: tip, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER,
            isAutoscaleEnabled: fit, minTextScale: 0.55f);
        for (int i = 0; i < items.Count; i++) c.AddItem(i, items[i], sort: false);
        c.SelectItemByKey(Math.Max(0, selectedItem), sendEvent: false);
        c.ItemSelected += () => Guard(() => set((int)c.GetSelectedKey()));
        Controls.Add(c);
        y += RowH;
    }

    /// <summary>A screen's app: None, then every app; an app that isn't there now (its plugin not loaded) stays in the list.</summary>
    private void AppRow(string text, List<(string Key, string Label, string Tip)> apps, string current, Action<string> set, bool wide = false)
    {
        var keys = new List<string> { "" };
        var names = new List<string> { "None" };
        foreach (var a in apps) { keys.Add(a.Key); names.Add(a.Label); }
        int at = keys.FindIndex(k => k.Equals(current ?? "", StringComparison.OrdinalIgnoreCase));
        if (at < 0) { keys.Add(current); names.Add(KnownName(current) + " (not loaded)"); at = keys.Count - 1; }
        Combo(text, "The app on this screen. Apps from plugins that aren't loaded, and tags this ship doesn't have, show \"(not loaded)\".", names, at, i => set(keys[i]), wide, fit: true);
    }

    private static string KnownName(string key)
    {
        if (key.Equals(Desk.DockViewKey, StringComparison.OrdinalIgnoreCase)) return "DOCK - Docking Assist";
        if (key.Equals(DeskCamera.DockKey, StringComparison.OrdinalIgnoreCase)) return "CAM - Dock camera";
        if (key.Equals(Desk.TargetKey, StringComparison.OrdinalIgnoreCase)) return "CAM - Target camera";
        if (DeskCamera.IsHub(key)) return "CAM - Camera groups";
        if (DeskCamera.IsGroup(key)) return "CAM - Group: " + DeskCamera.GroupName(key);
        switch (key.ToLowerInvariant())
        {
            case "map.preview": return "MAP - System map";
            case "map.route": return "MAP - Route";
            case "map.info": return "MAP - Route info";
            case "dc.hull": return "DMG - Hull";
            case "dc.log": return "DMG - Damage log";
        }
        if (key.StartsWith("dc.view", StringComparison.OrdinalIgnoreCase)) return "DMG - View " + key.Substring(7);
        if (DeskCamera.IsCamera(key)) return "CAM - Camera";
        if (ScriptScreens.Is(key)) return ScriptScreens.NameOf(key);
        return key;
    }

    private static float Round(float v, float step) => (float)Math.Round(v / step) * step;

    private static string Short(string s, int n) => string.IsNullOrEmpty(s) ? "seat" : s.Length > n ? s.Substring(0, Math.Max(1, n - 1)) + "…" : s;
}
