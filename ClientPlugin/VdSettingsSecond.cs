using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Sandbox.Graphics;
using Sandbox.Graphics.GUI;
using VRage.Game;
using VRage.Input;
using VRage.Utils;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The settings window's 2nd Screen tab: the second screen's window and its screens, and the other Protogen plugins'
/// windows on the monitors it uses (never the game's). A preview of one of them on the left as the shared second screen
/// lays it out, with a button for each when there are several (the 3D Star Map, Damage Control and Docking Solutions in blue, this window in amber with its screens drawn live: drag one to move
/// it, its corner or the wheel to resize it, arrows to nudge; drag a window's edge or corner to size it, inside it (off
/// this window's screens) to move it, right-click for its automatic place; click another plugin's window to pick it;
/// the same moving and sizing as the other plugins' tabs and the second screen's own Edit layout). On the right the
/// picked screen or window, this window's own settings, and each other plugin's switches.
/// </summary>
internal sealed partial class VdSettingsScreen
{
    private const int SecondPage = 3;
    private static int ssSel;
    /// <summary>Another plugin's window picked in the preview (its hub name), or null.</summary>
    private static string ssOther;
    /// <summary>The monitor in the preview (DeviceName); null: the one with the picked window.</summary>
    private static string ssScreen;
    /// <summary>The monitors in use when the controls were made, and as drawn last: made again when they differ.</summary>
    private string ssScreensMade = "", ssScreensNow = "";
    private Vector4? ssPreview;
    private List<HudPanel> ssWork;
    private bool ssDragging, ssResizing;
    private float ssGrabX, ssGrabY;
    /// <summary>This window's box in the preview (screen pixels), its width over height, and every window's box.</summary>
    private RectangleF ssBoxPx;
    private float ssAspect = 16f / 9 * 0.4f;
    private readonly List<(string Name, RectangleF Box)> ssBoxes = new List<(string, RectangleF)>();
    /// <summary>The windows' boxes, moved and sized the same way as in the other plugins' tabs and on the second screen.</summary>
    private readonly SecondScreenHub.Editor ssLayout = new SecondScreenHub.Editor();
    /// <summary>The area below the row of buttons in the preview (screen pixels); the window under the mouse.</summary>
    private RectangleF ssAreaPx;
    private string ssHover;

    private static readonly int[] Shares = { 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70 };
    private static readonly string[] Sides = { "left", "right", "top", "bottom" };
    private static readonly string[] SideNames = { "Left of the map", "Right of the map", "Above the map", "Below the map" };

    private void SecondPageControls(float top)
    {
        var s = VdConfig.Current;
        var seat = Target(out _);
        ssWork = SecondScreen.Panels.Select(p => p.Copy()).ToList();
        hudNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in Desk.Apps(seat)) hudNames[a.Key] = a.Label;
        if (ssSel >= ssWork.Count) ssSel = ssWork.Count - 1;
        var others = SecondScreen.Others();
        if (ssOther != null && others.All(m => m.Name != ssOther)) ssOther = null;
        var screens = SecondScreen.Previews();
        ssScreensMade = ssScreensNow = ScreensKey(screens);

        // ---- the switch, the preview, each screen's switch
        Column(LeftLabelX, LeftControlX, HudControlW, top);
        if (!SecondScreen.Available) Note(SecondScreen.Unavailable, new Vector4(1f, 0.55f, 0.45f, 1));
        Check("Second screen on", "Opens a window on another monitor (never the one with the game) with the screens below, beside the 3D Star Map's, Damage " +
            "Control's and Docking Solutions' second screens when they're on. Saved; it opens whenever you're in a world and a second monitor is connected.", s.SecondOn, v =>
        {
            SecondScreen.SetOn(v);
            RecreateControls(false);
        });
        if (s.SecondOn && SecondScreen.Hidden && SecondScreen.HasMonitor)
        {
            // on the switch's own row, right of it: the rows below keep their room
            Controls.Add(new MyGuiControlButton(new Vector2(controlX + controlW, y - RowH), text: new StringBuilder("Show it"),
                toolTip: "Brings the window back after it was hidden (its button at the top of the second screen, or its close button).",
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_RIGHT_AND_VERTICAL_CENTER,
                onButtonClick: _ => Guard(() => { SecondScreen.Show(); RecreateControls(false); }))
                { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(0.15f, 0.036f) });
        }
        // the preview takes what the rows below it leave, down to a gap above the hint line
        const float sectionH = 0.012f + RowH * 0.8f;
        float below = (SecondScreen.Available ? RowH : 0) + sectionH + (ssWork.Count == 0 ? RowH * 0.55f : (ssWork.Count + SwitchesPerRow - 1) / SwitchesPerRow * RowH * 0.85f)
            + sectionH + (others.Count == 0 ? RowH * 1.1f : (others.Count + OthersPerRow(others.Count) - 1) / OthersPerRow(others.Count) * RowH);
        if (screens.Count > 1) ScreenButtons(screens);
        float previewH = MathHelper.Clamp(H / 2 - 0.13f + RowH * 0.5f - y - below, 0.24f, 0.4f);
        ssPreview = new Vector4(LeftLabelX, y - 0.012f, HudPreviewW, previewH);
        y += previewH + 0.012f;
        if (SecondScreen.Available)
            HalfButtons("Edit on 2nd screen", "Puts the windows' boxes over the second screen itself to drag and size them there (the same as the Edit layout button at its top); with several monitors, Next screen there moves the picked window to another. Done or Esc ends it.",
                () =>
                {
                    var hub = SecondScreen.Hub;
                    if (SecondScreenHub.EditingAny) hub?.EndEditAny();
                    else if (!SecondScreen.HasMonitor) note = "The editor needs a second monitor: it would cover the game.";
                    else if (hub == null || !hub.StartEdit()) note = "No second screen is on to edit.";
                    RecreateControls(false);
                },
                "Reset layout", "Every window back in its automatic place: the map takes the rest, the others share the column beside it.", () =>
                {
                    SecondScreenHub.ResetLayout();
                    SecondScreen.Relayout();
                    note = "Every window is back in its automatic place.";
                    RecreateControls(false);
                });
        Section("SCREENS (" + ssWork.Count + " OF " + SecondScreen.Slots + ")");
        if (ssWork.Count == 0) Note("No screens yet: Add screen, or Copy the HUD.");
        Switches(ssWork.Count, i => ssWork[i].On, i => NameOf(ssWork[i].App), ssOther == null ? ssSel : -1,
            (i, v) => SecondScreen.Change(list => { if (i < list.Count) list[i].On = v; }), "screen");
        Section("PLUGINS ON IT");
        if (others.Count == 0) Note("No other Protogen plugin with a second screen is loaded (3D Star Map, Damage Control, Docking Solutions, Route Planner).");
        OtherButtons(others);
        EndColumn();

        // ---- the picked screen or window, this window, the other plugins
        Column(0.11f, 0.24f, 0.2f, top);
        var picked = ssOther == null ? null : others.Find(m => m.Name == ssOther);
        if (picked != null) OtherRows(picked);
        else if (ssSel >= 0 && ssSel < ssWork.Count)
        {
            var p = ssWork[ssSel];
            int sel = ssSel;
            Section("SCREEN " + (sel + 1) + "  ·  " + (p.H * 100).ToString("0", CultureInfo.InvariantCulture) + "% HIGH");
            AppRow("App", Desk.Apps(seat), p.App, key => { SecondScreen.Change(list => list[sel].App = key ?? ""); RecreateControls(false); }, wide: true);
            var shapes = new[] { ScreenShape.Square, ScreenShape.Wide, ScreenShape.Classic };
            Combo("Shape", "The game's own LCD shapes: Square like the LCD Panel, Wide like the Wide LCD, and 4:3 like the camera feeds.",
                shapes.Select(DeskLayout.ShapeName).ToList(), Array.IndexOf(shapes, p.Shape), i =>
                {
                    SecondScreen.Change(list =>
                    {
                        var q = list[sel];
                        float h = q.H;
                        q.Shape = shapes[i];
                        q.W = h * q.Aspect;
                        Hud.FitTo(q, ssAspect);
                    });
                    RecreateControls(false);
                });
            HalfButtons("Smaller", "A tenth smaller (mouse wheel down over the preview).", () => SecondResize(1 / 1.1f),
                        "Bigger", "A tenth bigger (mouse wheel up over the preview).", () => SecondResize(1.1f));
        }
        else Section("SCREEN");
        if (picked == null)
            HalfButtons("Remove", "Takes the picked screen away; the ones after it move up a number.", () =>
            {
                if (ssSel < 0 || ssSel >= ssWork.Count) return;
                int sel = ssSel;
                SecondScreen.Change(list => list.RemoveAt(sel));
                ssSel = Math.Max(0, sel - 1);
                RecreateControls(false);
            }, "Add screen", ssWork.Count < SecondScreen.Slots ? "A new 4:3 screen in the window's first free spot." : "Up to " + SecondScreen.Slots + " screens.", () =>
            {
                if (ssWork.Count >= SecondScreen.Slots) { note = "The second screen has up to " + SecondScreen.Slots + " screens."; RecreateControls(false); return; }
                var p = FreeSpot(ssWork, ssAspect);
                SecondScreen.Change(list => list.Add(p));
                ssSel = ssWork.Count;
                ssOther = null;
                RecreateControls(false);
            });

        // another plugin's window picked: its rows take the column (Back to my screens brings these back)
        if (picked != null) { EndColumn(); return; }
        Section("THIS WINDOW");
        Status("State", SecondScreen.State);
        if (SecondScreen.Available)
        {
            MonitorRow("this window", s.SecondMonitor, SecondScreen.SetMonitor);
            Combo("Share", "How much of the monitor this window takes beside the 3D Star Map (the other plugins' windows share the column with it).",
                Shares.Select(v => v + "% beside the map").ToList(), Math.Max(0, Array.IndexOf(Shares, Nearest(s.SecondShare))),
                i => { VdConfig.Change(x => x.SecondShare = Shares[i]); SecondScreen.Hub?.Replaced(); RecreateControls(false); });
            if (SecondScreenHub.GetPart(SecondScreen.HubName, out _))
            {
                Button("Automatic place", "This window is placed by hand in the preview: back to its automatic place (right-click it there does the same).", () =>
                {
                    SecondScreenHub.ClearPart(SecondScreen.HubName);
                    SecondScreen.Relayout();
                    RecreateControls(false);
                }, labelled: false);
                y += RowH;
            }
            Check("Fill its place", "Borderless, filling the place it's given on the monitor. Off: a normal window you move and size yourself. " +
                "While other plugins' second screens are on too, every window fills its place.",
                s.SecondFill, v => { SecondScreen.SetFill(v); RecreateControls(false); });
        }
        Combo("Frame", "The thin edge round each screen on the second screen: the theme's, none, or a colour.", Frames.Names, Frames.IndexOf(s.SecondFrame),
            i => Set(x => x.SecondFrame = Frames.Keys[i]));
        Button("Copy the HUD", "Replaces the second screen's screens with the HUD panels (their apps, shapes and places). The HUD keeps its own.", () =>
        {
            var hud = Hud.Panels.Take(SecondScreen.Slots).Select(p => p.Copy()).ToList();
            if (hud.Count == 0) { note = "There are no HUD panels to copy."; RecreateControls(false); return; }
            foreach (var p in hud) Hud.FitTo(p, ssAspect);
            SecondScreen.Change(list => { list.Clear(); list.AddRange(hud); });
            ssSel = 0; ssOther = null;
            note = "Copied " + hud.Count + " HUD panel(s) onto the second screen.";
            RecreateControls(false);
        }, labelled: false);
        y += RowH;
        EndColumn();
    }

    /// <summary>The Monitor row of a window: Auto, then each monitor but the game's. One that can't be used now shows as Auto, and is kept.</summary>
    private void MonitorRow(string whose, string device, Action<string> set)
    {
        var choices = SecondScreenHub.Choices();
        Combo("Monitor", "The monitor " + whose + " stands on. Auto: with the other plugins' windows. The monitor with the game isn't listed: nothing opens there.",
            choices.Select(c => c.Value).ToList(), Math.Max(0, choices.FindIndex(c => c.Key == device)), i =>
            {
                set(choices[i].Key);
                ssScreen = null;
                RecreateControls(false);
            }, fit: true);
    }

    private static string ScreensKey(List<SecondScreenHub.ScreenPreview> screens) => string.Join("|", screens.Select(p => p.Mon.Device));

    /// <summary>The monitor to show: the one chosen above the preview, else the picked window's, else the first; null when none is in use.</summary>
    private static SecondScreenHub.ScreenPreview ShownScreen(List<SecondScreenHub.ScreenPreview> screens)
    {
        string name = ssOther ?? SecondScreen.HubName;
        return screens.Find(p => ssScreen != null && p.Mon.Device == ssScreen) ?? screens.Find(p => p.Members.Exists(m => m.Name == name))
            ?? (screens.Count > 0 ? screens[0] : null);
    }

    /// <summary>With several monitors in use: a button for each above the preview.</summary>
    private void ScreenButtons(List<SecondScreenHub.ScreenPreview> screens)
    {
        var now = ShownScreen(screens);
        float gap = 0.006f, w = Math.Min(0.12f, (HudPreviewW - gap * (screens.Count - 1)) / screens.Count);
        for (int k = 0; k < screens.Count; k++)
        {
            string device = screens[k].Mon.Device;
            Controls.Add(new MyGuiControlButton(new Vector2(LeftLabelX + k * (w + gap), y), text: new StringBuilder(screens[k].Title),
                toolTip: "Shows this monitor in the preview: " + string.Join(", ", screens[k].Members.Select(m => m.Name)) + ".", textScale: 0.62f,
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER,
                onButtonClick: _ => Guard(() => { ssScreen = device; RecreateControls(false); }))
                { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(w, 0.032f), Checked = screens[k] == now });
        }
        y += RowH * 0.85f;
    }

    /// <summary>Three, or four when there would be more than three rows of them.</summary>
    private static int OthersPerRow(int count) => count > 9 ? 4 : 3;

    /// <summary>A button per other plugin, its name over its state; it picks the plugin's window, whose rows show on the right.</summary>
    private void OtherButtons(List<SecondScreenHub.Member> others)
    {
        int row = OthersPerRow(others.Count);
        float x0 = labelX + 0.01f, gap = 0.006f, w = (controlX + controlW - x0 - gap * (row - 1)) / row;
        for (int k = 0; k < others.Count; k++)
        {
            var m = others[k];
            bool on = m.Read("On", m.Wanted);
            string state = !on ? "off" : !m.Wanted ? (SecondScreen.HasMonitor ? "on" : "no monitor") : m.Shown ? "shown" : m.Read("Auto", false) ? "auto" : "hidden";
            Controls.Add(new MyGuiControlButton(new Vector2(x0 + k % row * (w + gap), y), text: new StringBuilder(Short(m.Name, row > 3 ? 10 : 15) + ": " + state),
                toolTip: m.Name + " (" + (state == "no monitor" ? "on, needs a second monitor" : state) + "): picks its window. Switching it on or off, showing or hiding it and its place show on the right.", textScale: 0.62f,
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER,
                onButtonClick: _ => Guard(() => { ssOther = m.Name; ssScreen = null; RecreateControls(false); }))
                { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(w, 0.036f), Checked = ssOther == m.Name });
            if (k % row == row - 1 || k == others.Count - 1) y += RowH;
        }
    }

    /// <summary>The picked plugin's window: its switches, share and (the map's) where the others go.</summary>
    private void OtherRows(SecondScreenHub.Member m)
    {
        Section(m.Name.ToUpperInvariant());
        bool v2 = m.Set != null;
        bool on = m.Read("On", m.Wanted);
        Status("State", !on ? "Off" : !m.Wanted ? (SecondScreen.HasMonitor ? "On (opens in a world)" : SecondScreen.NeedsMonitor) : m.Shown ? (m.Full ? "Shown" : "Shown, a normal window") : m.Read("Auto", false) ? "Hidden until needed" : "Hidden");
        if (!v2) Note(m.Name + " is an older version: only show and hide work from here; its own settings do the rest.");
        HalfButtons(on ? "Turn off" : "Turn on", "Switches " + m.Name + "'s second screen on or off (saved in its settings).", () =>
        {
            if (!m.Write("On", !on)) note = "Switch it in " + m.Name + "'s own settings.";
            RecreateControls(false);
        }, m.Shown ? "Hide" : "Show", "Shows or hides its window for now (not saved).", () =>
        {
            if (m.Wanted) { try { m.SetShown(!m.Shown); } catch { } }
            RecreateControls(false);
        });
        int share = m.Read("Share", m.Share);
        if (v2 && share > 0)
            Combo("Share", "How much of the monitor " + m.Name + "'s window takes beside the map.", Shares.Select(x => x + "% beside the map").ToList(),
                Math.Max(0, Array.IndexOf(Shares, Nearest(share))), i => { m.Write("Share", Shares[i]); RecreateControls(false); });
        string side = m.Read<string>("Side", null);
        if (v2 && side != null)
            Combo("Others' side", "Where the map puts the other plugins' windows on its monitor.", SideNames, Math.Max(0, Array.IndexOf(Sides, side)),
                i => { m.Write("Side", Sides[i]); RecreateControls(false); });
        if (v2 && m.Get?.Invoke("Auto") is bool auto)
            Check("Hide until needed", "Its window stays hidden until " + m.Name + " has something to show (Docking Solutions: a connector in range), then comes up by itself and goes again after. Its button at the top of the second screen shows it before that.",
                auto, x => { m.Write("Auto", x); RecreateControls(false); });
        if (v2 && m.Get?.Invoke("Fill") is bool fill)
            Check("Fill its place", "Borderless, filling its place on the monitor; off: a normal window.", fill, x => { m.Write("Fill", x); RecreateControls(false); });
        if (v2 && m.Get?.Invoke("Monitor") is string mon && SecondScreen.Available)
            MonitorRow(m.Name + "'s window", mon, d => m.Write("Monitor", d));
        if (SecondScreenHub.GetPart(m.Name, out _))
        {
            Button("Automatic place", m.Name + "'s window is placed by hand: back to its automatic place (right-click it in the preview does the same).", () =>
            {
                SecondScreenHub.ClearPart(m.Name);
                SecondScreen.Relayout();
                RecreateControls(false);
            }, labelled: false);
            y += RowH;
        }
        Button("Back to my screens", "Picks this window's screens again.", () => { ssOther = null; ssScreen = null; RecreateControls(false); }, labelled: false);
        y += RowH;
    }

    private static int Nearest(int pct) => Shares.OrderBy(x => Math.Abs(x - pct)).First();

    /// <summary>A new 4:3 screen a third of the window high, in the first spot along the top rows that's free.</summary>
    private static HudPanel FreeSpot(List<HudPanel> list, float aspect)
    {
        var p = new HudPanel { App = "", W = 0.45f * 4 / 3f, Shape = ScreenShape.Classic, On = true };
        p.W = p.Aspect * 0.32f;
        float pw = p.W / Math.Max(0.1f, aspect), ph = p.H;
        for (float yy = 0.01f; yy + ph <= 1.001f; yy += 0.02f)
            for (float xx = 0.01f; xx + pw <= 1.001f; xx += 0.02f)
            {
                bool clash = false;
                foreach (var q in list)
                {
                    float qw = q.W / Math.Max(0.1f, aspect);
                    if (xx < q.X + qw && q.X < xx + pw && yy < q.Y + q.H && q.Y < yy + ph) { clash = true; break; }
                }
                if (!clash) { p.X = xx; p.Y = yy; return p; }
            }
        p.X = 0.02f; p.Y = 0.02f;
        Hud.FitTo(p, aspect);
        return p;
    }

    private void SecondResize(float factor)
    {
        if (ssSel < 0 || ssSel >= ssWork.Count) return;
        int sel = ssSel;
        float aspect = ssAspect;
        SecondScreen.Change(list =>
        {
            var q = list[sel];
            float cx = q.X + q.W / aspect / 2, cy = q.Y + q.H / 2;
            q.W = MathHelper.Clamp(q.W * factor, Hud.MinW, Hud.MaxW);
            q.X = cx - q.W / aspect / 2;
            q.Y = cy - q.H / 2;
            Hud.FitTo(q, aspect);
        });
        RecreateControls(false);
    }

    /// <summary>The mouse over this window's box in the preview, as a fraction of it.</summary>
    private bool SecondMouse(out float fx, out float fy, out float mx, out float my)
    {
        var m = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(MyGuiManager.MouseCursorPosition);
        mx = m.X; my = m.Y;
        fx = fy = 0;
        if (ssBoxPx.Width <= 0) return false;
        fx = (m.X - ssBoxPx.X) / ssBoxPx.Width;
        fy = (m.Y - ssBoxPx.Y) / ssBoxPx.Height;
        return fx >= 0 && fx <= 1 && fy >= 0 && fy <= 1;
    }

    /// <summary>The 2nd Screen preview's mouse and keys; true when it used the input.</summary>
    private bool SecondInput()
    {
        if (page != SecondPage || ssWork == null || ssPreview == null) return false;
        // a monitor came or went, or a window moved to another: the buttons above the preview follow
        if (ssScreensNow != ssScreensMade && !ssLayout.Busy && !ssDragging && !ssResizing) { RecreateControls(false); return false; }
        var input = MyInput.Static;
        bool inside = SecondMouse(out float fx, out float fy, out float mx, out float my);
        if (LayoutInput(input, inside, mx, my, fx, fy)) return true;
        if (ssDragging || ssResizing)
        {
            if (input.IsLeftMousePressed())
            {
                var p = ssWork[ssSel];
                if (ssDragging) { p.X = Snap(fx - ssGrabX); p.Y = Snap(fy - ssGrabY); }
                else p.W = Math.Max((fx - p.X) * ssAspect, (fy - p.Y) * p.Aspect);
                Hud.FitTo(p, ssAspect);
                return true;
            }
            ssDragging = ssResizing = false;
            string text = Hud.Format(ssWork);
            VdConfig.Change(x => x.Second = text);
            RecreateControls(false);
            return true;
        }
        if (input.IsNewLeftMousePressed())
        {
            if (inside)
            {
                float handle = 10f / Math.Max(1, ssBoxPx.Height);
                if (ssOther == null && ssSel >= 0 && ssSel < ssWork.Count)
                {
                    var p = ssWork[ssSel];
                    if (Math.Abs(fx - (p.X + p.W / ssAspect)) < handle / ssAspect * 1.5f && Math.Abs(fy - (p.Y + p.H)) < handle * 1.5f) { ssResizing = true; return true; }
                }
                for (int i = ssWork.Count - 1; i >= 0; i--)
                {
                    var p = ssWork[i];
                    if (fx < p.X || fx > p.X + p.W / ssAspect || fy < p.Y || fy > p.Y + p.H) continue;
                    bool changed = ssSel != i || ssOther != null;
                    ssSel = i; ssOther = null;
                    ssGrabX = fx - p.X; ssGrabY = fy - p.Y;
                    if (changed) RecreateControls(false);
                    ssDragging = true;
                    return true;
                }
                if (ssOther != null) { ssOther = null; RecreateControls(false); }
                return true;
            }
        }
        if (inside)
        {
            int wheel = input.DeltaMouseScrollWheelValue();
            if (wheel != 0 && ssSel >= 0 && ssOther == null) { SecondResize(wheel > 0 ? 1.1f : 1 / 1.1f); return true; }
        }
        if (ssOther == null && ssSel >= 0 && ssSel < ssWork.Count && !(FocusedControl is MyGuiControlCombobox) && !(FocusedControl is MyGuiControlTextbox))
        {
            float step = 0.005f;
            int dx = input.IsNewKeyPressed(MyKeys.Left) ? -1 : input.IsNewKeyPressed(MyKeys.Right) ? 1 : 0;
            int dy = input.IsNewKeyPressed(MyKeys.Up) ? -1 : input.IsNewKeyPressed(MyKeys.Down) ? 1 : 0;
            if (dx != 0 || dy != 0)
            {
                int sel = ssSel;
                float aspect = ssAspect;
                SecondScreen.Change(list => { var q = list[sel]; q.X += dx * step; q.Y += dy * step; Hud.FitTo(q, aspect); });
                RecreateControls(false);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The windows' boxes in the preview: an edge or corner sizes a window, a press inside another plugin's window picks it
    /// and drags it, inside this one off its screens drags it, the wheel over another window scales it, right-click puts a
    /// window back in its automatic place. True when it used the input (this window's screens get the rest).
    /// </summary>
    private bool LayoutInput(IMyInput input, bool onMine, float mx, float my, float sfx, float sfy)
    {
        if (ssAreaPx.Width <= 0 || ssAreaPx.Height <= 0 || ssDragging || ssResizing) { if (!ssLayout.Busy) ssHover = null; if (!ssLayout.Busy) return false; }
        float fx = (mx - ssAreaPx.X) / ssAreaPx.Width, fy = (my - ssAreaPx.Y) / ssAreaPx.Height;
        if (ssLayout.Busy)
        {
            if (input.IsLeftMousePressed()) { ssLayout.Move(fx, fy); return true; }
            ssLayout.Up();
            SecondScreen.Relayout();
            RecreateControls(false);
            return true;
        }
        float hx = 6f / ssAreaPx.Width, hy = 6f / ssAreaPx.Height;
        int edges = ssLayout.EdgesAt(fx, fy, hx, hy, out var item);
        ssHover = edges != 0 ? item?.Name : null;
        if (ssHover == null) return false;
        bool mine = ssHover == SecondScreen.HubName;
        // inside this window: its screens first, the window itself only off them
        if (mine && edges == 15 && OnMyScreen(sfx, sfy)) return false;
        if (input.IsNewLeftMousePressed())
        {
            ssLayout.Down(fx, fy, hx, hy);
            if (!mine && ssOther != ssHover) { ssOther = ssHover; RecreateControls(false); }
            return true;
        }
        if (input.IsNewRightMousePressed())
        {
            SecondScreenHub.ClearPart(ssHover);
            SecondScreen.Relayout();
            note = ssHover + " is back in its automatic place.";
            RecreateControls(false);
            return true;
        }
        int wheel = input.DeltaMouseScrollWheelValue();
        if (wheel != 0 && !mine)
        {
            ssLayout.Picked = ssHover;
            if (ssLayout.Scale(wheel > 0 ? 1.1f : 1 / 1.1f)) SecondScreen.Relayout();
            return true;
        }
        return false;
    }

    /// <summary>A point in this window's box (fractions of it) on one of its screens.</summary>
    private bool OnMyScreen(float fx, float fy)
    {
        if (ssWork == null) return false;
        foreach (var p in ssWork)
        {
            var fit = p.Copy();
            Hud.FitTo(fit, ssAspect);
            if (fx >= fit.X && fx <= fit.X + fit.W / ssAspect && fy >= fit.Y && fy <= fit.Y + fit.H) return true;
        }
        if (ssOther == null && ssSel >= 0 && ssSel < ssWork.Count)
        {
            // the picked screen's resize handle sits on its corner
            var p = ssWork[ssSel];
            float handle = 10f / Math.Max(1, ssBoxPx.Height) * 1.5f;
            if (Math.Abs(fx - (p.X + p.W / ssAspect)) < handle / ssAspect && Math.Abs(fy - (p.Y + p.H)) < handle) return true;
        }
        return false;
    }

    /// <summary>The second screen's monitor as laid out: the other plugins' windows, the row of buttons, and this window with its screens.</summary>
    private void DrawSecondPreview(Vector4 pv)
    {
        var tl = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(GetPosition() + new Vector2(pv.X, pv.Y));
        var br = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(GetPosition() + new Vector2(pv.X + pv.Z, pv.Y + pv.W));
        float bw = br.X - tl.X, bh = br.Y - tl.Y;
        float u = MyGuiManager.GetSafeFullscreenRectangle().Height / 1080f;
        float line = Math.Max(1, (float)Math.Round(u));
        var screens = SecondScreen.Previews();
        ssScreensNow = ScreensKey(screens);
        var shown = ShownScreen(screens);
        float monAspect = shown?.Aspect ?? 16f / 9;
        var bar = shown?.Bar;
        var area = shown?.Area;
        // this window's shape also while another monitor is in the preview: its screens can still be changed on the right
        foreach (var p in screens)
            foreach (var b in p.Boxes)
                if (b.Name == SecondScreen.HubName && b.H > 0) ssAspect = b.W * p.Aspect / b.H;
        float dw = Math.Min(bw, bh * monAspect), dh = dw / monAspect;
        float ox = (float)Math.Round(tl.X + (bw - dw) / 2), oy = (float)Math.Round(tl.Y + (bh - dh) / 2);

        var c = canvas;
        c.Clear();
        c.Rect(ox, oy, dw, dh, new Color(0, 0, 0, 190));
        Outline(c, ox, oy, dw, dh, line, new Color(255, 255, 255, 50), 0);
        ssBoxes.Clear();
        ssBoxPx = default;
        if (area == null)
        {
            ssAreaPx = default;
            ssLayout.Set(new List<SecondScreenHub.Editor.Item>());
            c.Text(!SecondScreen.Available ? SecondScreen.Unavailable : SecondScreen.HasMonitor ? "Your second monitor" : SecondScreen.NeedsMonitor, ox + dw / 2, oy + dh / 2 - 8 * u, 14 * u, new Color(200, 200, 200, 200), ProtogenVirtualDisplays.Align.Center, false);
            c.Replay(0, 0);
            return;
        }
        if (bar != null && bar.W > 0)
        {
            c.Rect(ox + bar.X * dw, oy + bar.Y * dh, bar.W * dw, bar.H * dh, new Color(30, 40, 50, 230));
            c.Text("plugin buttons  ·  Edit layout", ox + bar.X * dw + 4 * u, oy + bar.Y * dh + 1 * u, Math.Max(8 * u, Math.Min(12 * u, bar.H * dh * 0.8f)), new Color(150, 180, 200, 200), ProtogenVirtualDisplays.Align.Left, false);
        }
        ssAreaPx = new RectangleF(ox + area.X * dw, oy + area.Y * dh, area.W * dw, area.H * dh);
        ssLayout.Set(SecondScreenHub.EditorItems(area, shown.Boxes));
        bool vdOff = !VdConfig.Current.SecondOn;
        var A = ssAreaPx;
        foreach (var b in shown.Boxes)
        {
            // while a window is being dragged, its box follows the editor's
            var it = ssLayout.Items.Find(k => k.Name == b.Name);
            bool dragged = ssLayout.Busy && it != null && ssLayout.Picked == b.Name;
            float x, yy, w, h;
            if (dragged)
            {
                x = (float)Math.Round(A.X + it.Box.X * A.Width); yy = (float)Math.Round(A.Y + it.Box.Y * A.Height);
                w = (float)Math.Round(it.Box.W * A.Width); h = (float)Math.Round(it.Box.H * A.Height);
            }
            else
            {
                x = (float)Math.Round(ox + b.X * dw); yy = (float)Math.Round(oy + b.Y * dh);
                w = (float)Math.Round(b.W * dw); h = (float)Math.Round(b.H * dh);
            }
            ssBoxes.Add((b.Name, new RectangleF(x, yy, w, h)));
            bool hot = b.Name == ssHover || dragged;
            float hs = Math.Max(4, 6 * u);
            string size = b.Custom || dragged ? (int)Math.Round((it?.Box.W ?? b.W) * 100) + "% x " + (int)Math.Round((it?.Box.H ?? b.H) * 100) + "%" : "automatic";
            if (b.Name == SecondScreen.HubName)
            {
                ssBoxPx = new RectangleF(x, yy, w, h);
                ssAspect = w / Math.Max(1f, h);
                c.Rect(x, yy, w, h, new Color(40, 28, 8, vdOff ? 120 : 200));
                var oc = hot ? new Color(255, 210, 140) : new Color(255, 176, 0, vdOff ? 110 : 220);
                Outline(c, x, yy, w, h, hot ? line * 2 : line, oc, vdOff ? 6 * u : 0);
                c.Text((vdOff ? "Virtual Displays (off)" : "Virtual Displays") + "  ·  " + size, x + 4 * u, yy + h - 16 * u, 11 * u, new Color(255, 200, 120, vdOff ? 170 : 200), ProtogenVirtualDisplays.Align.Left, false);
                c.Rect(x + w - hs, yy + h - hs, hs, hs, oc);
                continue;
            }
            bool picked = ssOther == b.Name;
            c.Rect(x, yy, w, h, new Color(30, 80, 140, 70));
            var col = hot ? new Color(255, 210, 140) : picked ? new Color(255, 191, 90) : new Color(110, 180, 255, 220);
            Outline(c, x, yy, w, h, picked || hot ? line * 2 : line, col, 0);
            float px = Math.Max(9 * u, Math.Min(16 * u, h * 0.08f));
            int chars = Math.Max(4, (int)(w / (px * 0.5f)));
            c.Text(Short(b.Name, chars), x + w / 2, yy + h / 2 - px, px, new Color(190, 220, 255), ProtogenVirtualDisplays.Align.Center, false);
            c.Text(size + "  ·  drag, or click to pick", x + w / 2, yy + h / 2 + px * 0.3f, px * 0.7f, new Color(150, 180, 210, 200), ProtogenVirtualDisplays.Align.Center, false);
            c.Rect(x + w - hs, yy + h - hs, hs, hs, col);
        }
        c.Replay(0, 0);

        // this window's screens: each app as it looks there, then the edges, numbers and handle
        if (ssBoxPx.Width <= 0) return;
        var t = canvasTop;
        Desk.NextPreviewFrame();
        var o = ssBoxPx;
        for (int i = 0; i < ssWork.Count; i++)
        {
            var p = ssWork[i];
            bool sel = i == ssSel && ssOther == null;
            var fit = p.Copy();
            Hud.FitTo(fit, ssAspect);
            float x = (float)Math.Round(o.X + fit.X * o.Width), yy = (float)Math.Round(o.Y + fit.Y * o.Height);
            float h = (float)Math.Round(fit.H * o.Height), w = (float)Math.Round(h * fit.Aspect);
            bool drawn = false;
            if (p.On)
                try { drawn = Desk.DrawSecondPreview(i, p.App, x, yy, w, h); }
                catch (Exception ex) { Plugin.Log.Throttled("second screen preview app failed: " + ex.Message); }
            float px = Math.Max(9 * u, Math.Min(22 * u, h * 0.24f));
            if (!drawn)
            {
                byte a = p.On ? (byte)235 : (byte)120;
                t.Rect(x, yy, w, h, sel ? new Color(70, 52, 20, a) : new Color(34, 40, 48, a));
                t.Text((i + 1).ToString(), x + w / 2, yy + h / 2 - px * 1.1f, px * 1.1f, sel ? new Color(255, 210, 140) : new Color(220, 225, 230, p.On ? 255 : 140),
                    ProtogenVirtualDisplays.Align.Center, false);
                int chars = Math.Max(4, (int)(w / (px * 0.42f)));
                string name = p.On ? NameOf(p.App) : NameOf(p.App) + " (off)";
                t.Text(Short(name, chars), x + w / 2, yy + h / 2 + px * 0.2f, px * 0.55f, new Color(200, 205, 210, p.On ? 220 : 130), ProtogenVirtualDisplays.Align.Center, false);
            }
            else
            {
                float bs = Math.Max(12 * u, px * 0.9f);
                t.Rect(x, yy, bs, bs, sel ? new Color(255, 191, 90, 230) : new Color(20, 24, 30, 200));
                t.Text((i + 1).ToString(), x + bs / 2, yy + bs * 0.12f, bs * 0.75f, sel ? new Color(30, 22, 8) : new Color(220, 225, 230),
                    ProtogenVirtualDisplays.Align.Center, false);
            }
            var ec = sel ? new Color(255, 191, 90) : p.On ? new Color(150, 160, 170, 200) : new Color(110, 110, 110, 150);
            float e = sel ? line * 2 : line;
            t.Rect(x, yy, w, e, ec); t.Rect(x, yy + h - e, w, e, ec); t.Rect(x, yy, e, h, ec); t.Rect(x + w - e, yy, e, h, ec);
            if (sel)
            {
                float hs = 10 * u;
                t.Rect(x + w - hs, yy + h - hs, hs, hs, new Color(255, 191, 90));
            }
        }
        t.Replay(0, 0);
        t.Clear();
    }
}
