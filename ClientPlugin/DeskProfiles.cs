using System;
using System.Collections.Generic;
using System.Linq;
using VRage.ModAPI;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Saved virtual screen setups: a seat's screens (their places, shapes and apps, which are switched off, the distance and
/// background) under a name, to put on any seat later. Kept in VdSettings.DeskProfiles; the seat's on / off isn't part of one.
/// </summary>
internal static class DeskProfiles
{
    public static List<(string Name, string Data)> All() => Hud.ParseProfiles(VdConfig.Current.DeskProfiles);

    public static string Save(IMyEntity seat, string name)
    {
        name = Hud.CleanName(name);
        if (name.Length == 0) return "Screens: give the profile a name.";
        var d = Desk.DeskFor(seat);
        d.On = false;
        d.Tag = "";
        string data = Desk.FormatOne(d);
        var list = All();
        int at = list.FindIndex(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        bool replaced = at >= 0;
        if (replaced) list[at] = (list[at].Name, data); else list.Add((name, data));
        string text = Hud.FormatProfiles(list);
        VdConfig.Change(s => s.DeskProfiles = text);
        return "Screens profile \"" + (replaced ? list[at].Name : name) + "\" " + (replaced ? "saved over." : "saved.");
    }

    /// <summary>Puts a profile's screens on the seat (null: the default desk); the seat stays switched on or off as it was.</summary>
    public static string Load(IMyEntity seat, string name)
    {
        var p = All().FirstOrDefault(x => x.Name.Equals((name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        if (p.Name == null) return "Screens: no profile called \"" + name + "\". " + ListText();
        var saved = Desk.ParseOne(p.Data);
        if (saved == null) return "Screens: profile \"" + p.Name + "\" couldn't be read.";
        Desk.Change(seat, d =>
        {
            d.Layout = saved.Layout.ToList();
            d.Apps = saved.Apps.ToList();
            d.Hidden = saved.Hidden;
            d.Centred = saved.Centred;
            if (seat != null) { d.Distance = saved.Distance; d.Opacity = saved.Opacity; }
        });
        return "Screens profile \"" + p.Name + "\" put on " + (seat == null ? "the default desk." : "this seat.");
    }

    public static string Delete(string name)
    {
        var list = All();
        int at = list.FindIndex(x => x.Name.Equals((name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        if (at < 0) return "Screens: no profile called \"" + name + "\".";
        string gone = list[at].Name;
        list.RemoveAt(at);
        string text = Hud.FormatProfiles(list);
        VdConfig.Change(s => s.DeskProfiles = text);
        return "Screens profile \"" + gone + "\" deleted.";
    }

    public static string ListText()
    {
        var list = All();
        return list.Count == 0 ? "No screens profiles saved." : "Screens profiles: " + string.Join(", ", list.Select(x => x.Name)) + ".";
    }

    /// <summary>
    /// HUD panels as virtual screens: each hung where it shows on the display when you look straight ahead (the camera's
    /// field of view now), sized to the angle it covers, and moved to the nearest free room when it would overlap another.
    /// </summary>
    public static (List<ScreenPlace> Layout, List<string> Apps, int Hidden) FromHud(List<HudPanel> panels, double vFovRad, float displayAspect)
    {
        var layout = new List<ScreenPlace>();
        var apps = new List<string>();
        int hidden = 0;
        double tv = Math.Tan(Math.Max(0.2, vFovRad) / 2), th = tv * displayAspect;
        foreach (var p in panels)
        {
            if (layout.Count >= Desk.Slots) break;
            if (string.IsNullOrEmpty(p.App)) continue;
            double cx = p.X + p.W / displayAspect / 2, cy = p.Y + p.H / 2;
            double yaw = MathHelper.ToDegrees(Math.Atan((cx - 0.5) * 2 * th)), pitch = MathHelper.ToDegrees(Math.Atan((0.5 - cy) * 2 * tv));
            double angH = MathHelper.ToDegrees(2 * Math.Atan(p.H * tv));
            int k = MathHelper.Clamp((int)Math.Round(angH / (3 * DeskLayout.Cell)), DeskLayout.MinK, DeskLayout.MaxK);
            var probe = new ScreenPlace(0, 0, k, p.Shape);
            int x = (int)Math.Round(yaw / DeskLayout.Cell - probe.CellsW / 2.0), y = (int)Math.Round(-pitch / DeskLayout.Cell - probe.CellsH / 2.0);
            x = MathHelper.Clamp(x, DeskLayout.MinX, DeskLayout.MaxX - probe.CellsW);
            y = MathHelper.Clamp(y, DeskLayout.MinY, DeskLayout.MaxY - probe.CellsH);
            ScreenPlace? place = new ScreenPlace(x, y, k, p.Shape);
            if (!DeskLayout.Fits(layout, place.Value, -1)) place = Nearest(layout, x, y, k, p.Shape);
            if (place == null) continue;
            if (!p.On) hidden |= 1 << layout.Count;
            layout.Add(place.Value);
            apps.Add(p.App);
        }
        while (apps.Count < Desk.Slots) apps.Add("");
        return (layout, apps, hidden);
    }

    /// <summary>The free place nearest (x, y) for a screen of this size and shape, smaller sizes if none fits.</summary>
    private static ScreenPlace? Nearest(List<ScreenPlace> layout, int x, int y, int k, ScreenShape shape)
    {
        for (; k >= DeskLayout.MinK; k--)
        {
            ScreenPlace? best = null;
            int bestD = int.MaxValue;
            for (int yy = DeskLayout.MinY; yy <= DeskLayout.MaxY; yy++)
                for (int xx = DeskLayout.MinX; xx <= DeskLayout.MaxX; xx++)
                {
                    int d = (xx - x) * (xx - x) + (yy - y) * (yy - y);
                    if (d >= bestD) continue;
                    var c = new ScreenPlace(xx, yy, k, shape);
                    if (DeskLayout.Fits(layout, c, -1)) { best = c; bestD = d; }
                }
            if (best != null) return best;
        }
        return null;
    }
}
