using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Sandbox.Game.Entities;
using Sandbox.Game.World;
using Sandbox.Graphics;
using Sandbox.Graphics.GUI;
using VRage.Utils;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The settings window's Screens tab: one seat's virtual screens. Laid out like the HUD tab: on the left the seat and its
/// switch, the preview (click a screen to pick it, drag it, resize it by its corner or the wheel) and each screen's on / off;
/// on the right the picked screen (its app, shape, size, remove, add), the layout (ready-made ones, copying the HUD over,
/// going back to the default desk, distance and background) and the profiles.
/// </summary>
internal sealed partial class VdSettingsScreen
{
    /// <summary>How tall the preview is, and the switches per row under it (both tabs).</summary>
    private const float PreviewH = 0.3f;
    /// <summary>
    /// The left column (both tabs): the preview fills it from the labels' edge to the controls' right edge, so it stays on the
    /// column's dark panel, which ends a gap short of the right column's.
    /// </summary>
    private const float LeftLabelX = -0.44f, LeftControlX = -0.3f, LeftControlW = 0.36f, PreviewW = LeftControlX + LeftControlW - LeftLabelX;
    private const int SwitchesPerRow = 3;
    private MyGuiControlTextbox deskProfileName;
    /// <summary>The screens switched off in the seat being edited (bit i = screen i), for the preview.</summary>
    private int workHidden;

    private void DeskPage(float top)
    {
        var seat = Target(out var seats);
        var d = Desk.DeskFor(seat);
        editSeat = seat;
        work = d.Layout.ToList();
        workApps = d.Apps.ToList();
        workHidden = d.Hidden;
        appNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in Desk.Apps(seat)) appNames[a.Key] = a.Label;
        if (selected >= work.Count) selected = work.Count - 1;

        // ---- the seat, the preview, each screen's switch
        Column(LeftLabelX, LeftControlX, LeftControlW, top + 0.01f);
        columnTop = top;
        SeatPicker(seats, seat);
        if (seat != null)
            Check("Screens on", "On in this seat: the screens come up whenever you sit here in first person (the on / off key, the toolbar action, /vd on).",
                d.On, v => Desk.Change(seat, x => x.On = v));
        else
            Note("Every seat starts with this desk until you change it.");
        preview = new Vector4(LeftLabelX, y - 0.006f, PreviewW, PreviewH);
        y += PreviewH + 0.004f;
        Section("SCREENS (" + work.Count + " OF " + Desk.Slots + ")");
        Switches(work.Count, i => d.Shown(i), i => i < workApps.Count ? DeskAppName(workApps[i]) : "no app", selected,
            (i, v) => Desk.Change(seat, x => x.Show(i, v)), "/vd screen");
        EndColumn();

        // ---- the picked screen, the layout, the profiles
        Column(0.11f, 0.24f, 0.2f, top);
        if (selected >= 0 && selected < work.Count)
        {
            var p = work[selected];
            int slot = selected;
            Section("SCREEN " + (slot + 1) + "  ·  " + p.AngleW.ToString("0", CultureInfo.InvariantCulture) + "° WIDE");
            AppRow("App", Desk.Apps(seat), workApps[slot], key => { Desk.SetApp(seat, slot, key); RecreateControls(false); }, wide: true);
            var shapes = new[] { ScreenShape.Square, ScreenShape.Wide, ScreenShape.Classic };
            Combo("Shape", "The game's own LCD shapes: Square like the LCD Panel, Wide like the Wide LCD, and 4:3 like the camera feeds. " +
                "Apps and scripts made for those screens fit without stretching.",
                shapes.Select(DeskLayout.ShapeName).ToList(), Array.IndexOf(shapes, p.Shape), i => Reshape(shapes[i]));
            HalfButtons("Smaller", "One size step smaller (mouse wheel down over the preview).", () => Resize(-1),
                        "Bigger", "One size step bigger, if there's room (mouse wheel up over the preview).", () => Resize(1));
        }
        else Section("SCREEN");
        HalfButtons("Remove", work.Count > 1 ? "Takes the picked screen away; the ones after it move up a number, with their apps." : "A seat keeps at least one screen.", () =>
        {
            if (work.Count <= 1 || selected < 0) { note = "A seat keeps at least one screen."; RecreateControls(false); return; }
            int slot = selected;
            Desk.Change(seat, x => x.Remove(slot));
            selected = Math.Max(0, slot - 1);
            RecreateControls(false);
        }, "Add screen", work.Count < Desk.Slots ? "A new 4:3 screen wherever there's room, as near straight ahead as it can go." : "Up to " + Desk.Slots + " screens.", () =>
        {
            if (work.Count >= Desk.Slots) { note = "A seat has up to " + Desk.Slots + " screens."; RecreateControls(false); return; }
            var place = DeskLayout.FreePlace(work, 3, ScreenShape.Classic) ?? DeskLayout.FreePlace(work, 2, ScreenShape.Classic) ?? DeskLayout.FreePlace(work, 1, ScreenShape.Square);
            if (place == null) { note = "No room left on the grid: make a screen smaller first."; RecreateControls(false); return; }
            work.Add(place.Value);
            Save();
            selected = work.Count - 1;
            RecreateControls(false);
        });

        Section("LAYOUT");
        HalfButtons("Sides", "Ready-made: left, right, far left, far right, overhead, low centre, keeping the forward view clear.", () =>
            { Desk.Change(seat, x => x.UsePreset(false)); RecreateControls(false); },
            "Centre", "Ready-made: a row straight ahead (two rows of three for six).", () =>
            { Desk.Change(seat, x => x.UsePreset(true)); RecreateControls(false); });
        Action copyHud = () =>
        {
            var full = MyGuiManager.GetFullscreenRectangle();
            float aspect = full.Height > 0 ? (float)full.Width / full.Height : 16f / 9;
            var (layout, apps, hidden) = DeskProfiles.FromHud(Hud.Panels, Fov(), aspect);
            if (layout.Count == 0) { note = "The HUD has no panels with apps to copy."; RecreateControls(false); return; }
            Desk.Change(seat, x => { x.Layout = layout; x.Apps = apps; x.Hidden = hidden; });
            selected = 0;
            note = "Copied " + layout.Count + " HUD panel(s) onto " + (seat == null ? "the default desk." : "this seat's screens.");
            RecreateControls(false);
        };
        const string copyTip = "Replaces these screens with the HUD panels, each hung where it shows on your display when you look straight ahead. " +
                               "Save a profile first to keep the screens now.";
        if (seat != null && Desk.HasOwn(seat))
            HalfButtons("Copy the HUD", copyTip, copyHud, "Default desk", "Forgets this seat's own screens: it shows the default desk again.", () =>
            {
                Desk.Forget(seat);
                note = "This seat shows the default desk again.";
                RecreateControls(false);
            });
        else
        {
            Button("Copy the HUD", copyTip, copyHud, labelled: false);
            y += RowH;
        }
        if (seat != null)
        {
            Slider("Distance", Math.Max(Desk.MinDistance, Math.Min(Desk.MaxDistance, d.DistanceOrDefault)), Desk.MinDistance, Desk.MaxDistance,
                v => Desk.Change(seat, x => x.Distance = Round(v, 0.05f)), v => Round(v, 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + " m",
                "How far this seat's screens hang from your eyes. Lower it if a cockpit's walls or windows cover them.");
            Slider("Background", d.Opacity, 0, 100, v => Desk.Change(seat, x => x.Opacity = (int)(Math.Round(v / 5) * 5)),
                v => { int o = (int)(Math.Round(v / 5) * 5); return o == 0 ? "None" : o + "%"; },
                "How solid the screens' backgrounds are: 100% like a real screen, 0% for none (the apps float). The apps' own dark boxes fade with it.");
            Combo("Frame", "The thin edge round each screen, in every seat: the theme's, none, or a colour.", Frames.Names,
                Frames.IndexOf(VdConfig.Current.DeskFrame), i => VdConfig.Change(x => x.DeskFrame = Frames.Keys[i]));
        }

        ProfileRows(DeskProfiles.All().Select(x => x.Name).ToList(), null,
            "Puts a saved setup's screens on this seat (or the default desk): places, apps, which are off, distance and background. " +
            "Its on / off stays. /vd profile <name>.",
            name => DeskProfiles.Load(seat, name), ref deskProfileName, "",
            name => DeskProfiles.Save(seat, name), DeskProfiles.Delete);
        EndColumn();
    }

    private string DeskAppName(string app) =>
        string.IsNullOrEmpty(app) ? "no app" : appNames != null && appNames.TryGetValue(app, out var n) ? n : app;

    private static float Fov() =>
        MySector.MainCamera != null && MySector.MainCamera.FovWithZoom > 0.1f ? MySector.MainCamera.FovWithZoom : MathHelper.ToRadians(70);

    /// <summary>
    /// A tick box per screen or panel, a few to a row: on shows it, off hides it (its app and place are kept). The picked
    /// one's name is gold.
    /// </summary>
    private void Switches(int count, Func<int, bool> on, Func<int, string> name, int picked, Action<int, bool> set, string command)
    {
        float colW = (controlX + controlW - labelX - 0.01f) / SwitchesPerRow;
        int chars = Math.Max(6, (int)(colW / 0.0105f));
        for (int k = 0; k < count; k++)
        {
            int i = k;
            float x = labelX + 0.01f + (k % SwitchesPerRow) * colW;
            var box = new MyGuiControlCheckbox(new Vector2(x, y), toolTip: "Shows or hides this one (" + command + " " + (k + 1) + " on | off).", isChecked: on(k),
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER);
            box.IsCheckedChanged += cb => Guard(() => { set(i, cb.IsChecked); RecreateControls(false); });
            Controls.Add(box);
            Controls.Add(new MyGuiControlLabel(new Vector2(x + 0.032f, y), text: Short((k + 1) + " " + ShortName(name(k)), chars), textScale: 0.6f,
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER) { ColorMask = k == picked ? Gold : new Vector4(0.85f, 0.85f, 0.85f, 1) });
            if (k % SwitchesPerRow == SwitchesPerRow - 1 || k == count - 1) y += RowH * 0.85f;
        }
    }

    /// <summary>"SHIP - Ship console" as "Ship console": the group is left out where room is short.</summary>
    private static string ShortName(string name)
    {
        int dash = name.IndexOf(" - ", StringComparison.Ordinal);
        return dash > 0 && dash <= 10 ? name.Substring(dash + 3) : name;
    }

    /// <summary>The profiles: a Load list, the name to save under, Save and Delete. Used by both tabs.</summary>
    private void ProfileRows(List<string> names, string loaded, string loadTip, Func<string, string> load, ref MyGuiControlTextbox nameBox, string nameNow,
        Func<string, string> save, Func<string, string> delete)
    {
        Section("PROFILES");
        var items = new List<string> { names.Count == 0 ? "None saved yet" : "Load a profile..." };
        items.AddRange(names.Select(n => loaded != null && n.Equals(loaded, StringComparison.OrdinalIgnoreCase) ? n + " (loaded)" : n));
        Combo("Load", loadTip, items, 0, i =>
        {
            if (i <= 0 || i > names.Count) return;
            note = load(names[i - 1]);
            selected = hudSel = 0;
            RecreateControls(false);
        });
        Label("Name", "The name to save under. Saving with a profile's name saves over it.");
        var box = new MyGuiControlTextbox(new Vector2(controlX, y), nameNow ?? "", 24, textScale: 0.75f)
            { OriginAlign = MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER, Size = new Vector2(controlW, 0.04f) };
        Controls.Add(box);
        nameBox = box;
        y += RowH;
        HalfButtons("Save", "Saves the setup now under the name above.", () => { note = save(box.Text ?? ""); RecreateControls(false); },
                    "Delete", "Deletes the profile with the name above. What's set now stays.", () => { note = delete(box.Text ?? ""); RecreateControls(false); });
    }
}
