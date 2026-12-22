using System;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The reaction and drive monitor, after the tall drive monitor screens in The Expanse: a ladder for the reaction mass
/// (SDX2's water) and one for the batteries' charge, the reactor's output in cells that go from blue to red, a blinking vertical strip
/// with the worst problem aboard, status lamps down both sides and a lamp per fusion drive. Reads the same numbers as
/// the drive status screen (DriveStatus.Read).
/// </summary>
internal static class ReactionMonitor
{
    private static readonly Color Bg = new Color(24, 26, 28), Panel = new Color(12, 14, 16), Yel = new Color(215, 220, 120), YelD = new Color(120, 124, 70);
    private static readonly Color Cy = new Color(90, 200, 220), CyD = new Color(40, 90, 105), Wh = new Color(225, 230, 235), Gry = new Color(120, 125, 132);
    private static readonly Color Cell = new Color(190, 195, 200), Grn = new Color(70, 110, 80), Amb = new Color(235, 170, 90), Red = new Color(220, 70, 60);
    private static readonly Color Emb = new Color(200, 215, 220), Rule = new Color(200, 200, 230);

    private static Color Mix(Color a, Color b, float t) => new Color((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    private static string Vol(double l) => l >= 1000 ? (l / 1000).ToString(l < 100000 ? "0.0" : "0", ReactorApp.C) + " kL" : l.ToString("0", ReactorApp.C) + " L";

    private static string Time(double s)
    {
        if (double.IsNaN(s) || double.IsInfinity(s) || s < 0) return "--";
        if (s >= 3600) return ((int)(s / 3600)) + " h " + ((int)(s % 3600 / 60)).ToString("00") + " m";
        if (s >= 60) return ((int)(s / 60)) + " m " + ((int)(s % 60)).ToString("00") + " s";
        return ((int)s) + " s";
    }

    /// <summary>The worst problem aboard, and how bad (0 fine, 2 warning, 3 alarm).</summary>
    private static (string Text, int Level) Warning(DriveStatus.Data d)
    {
        bool burning = d.DrivesLit > 0 || d.Burn > 0;
        if (d.DriveCount > 0 && !d.HasWater) return ("ALARM: FUEL FEED DRY", 3);
        if (!float.IsNaN(d.Reac) && d.Reac > 0.97f) return ("ALARM: REACTOR OVERLOAD", 3);
        if (!float.IsNaN(d.O2) && d.O2 < 0.05f) return ("ALARM: OXYGEN CRITICAL", 3);
        if (!float.IsNaN(d.Water) && d.Water < 0.1f) return (d.Electric ? "WARNING: BATTERIES LOW" : "WARNING: REACTION MASS LOW", 2);
        if (!float.IsNaN(d.O2) && d.O2 < 0.2f) return ("WARNING: OXYGEN LOW", 2);
        if (d.DrivesDamaged > 0) return ("WARNING: DRIVE DAMAGED", 2);
        if (d.DrivesOffAxis > 0) return ("WARNING: DRIVE AXIS OFF", 2);
        if (!float.IsNaN(d.Reac) && d.Reac > 0.88f) return ("WARNING: REACTOR LOAD HIGH", 2);
        if (!float.IsNaN(d.Pwr) && d.Pwr > 0.9f) return ("WARNING: POWER LOAD HIGH", 2);
        if (AvgBat(d) < 0.1f) return ("WARNING: BATTERIES LOW", 2);
        return (burning ? "STATUS: UNDER BURN" : "STATUS: NOMINAL", 0);
    }

    private static float AvgBat(DriveStatus.Data d)
    {
        if (d.Bats.Count == 0 || d.StoredMax <= 0) return float.NaN;
        return MathHelper.Clamp(d.Stored / d.StoredMax, 0, 1);
    }

    /// <summary>The reaction and drive monitor into W x H: tall as in the show, or wide with the emblem and drives at the side.</summary>
    public static void Draw(IPaint p, DriveStatus.Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        bool wide = W > H * 1.15f;
        float dw = wide ? 1000 : 640, dh = wide ? 640 : 1000;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        var (warn, level) = Warning(d);
        if (wide)
        {
            Emblem(pen, 160, 130, 72);
            pen.Rect(30, 230, 260, 10, Yel);
            Drives(pen, d, 160, 270, 3, t);
            Lamps(pen, d, 340, 40, 112, true, t);
            Monitor(pen, d, 430, 30, 110, 520, warn, level, t);
            Lamps(pen, d, 875, 40, 96, false, t);
            Footer(pen, 30, 960, 620);
        }
        else
        {
            Emblem(pen, 320, 120, 72);
            pen.Rect(30, 116, 206, 10, Yel); pen.Rect(404, 116, 206, 10, Yel);
            Lamps(pen, d, 25, 260, 118, true, t);
            Lamps(pen, d, 555, 260, 100, false, t);
            Monitor(pen, d, 110, 220, 300, 740, warn, level, t);
            Drives(pen, d, 320, 850, 6, t);
            Footer(pen, 20, 620, 966);
        }
    }

    private static void Tri(Pen pen, float cx, float cy, float w, float h, float rot, Color c) =>
        pen.P.Tri(pen.X + cx * pen.K, pen.Y + cy * pen.K, w * pen.K, h * pen.K, rot, c);

    /// <summary>A plain mark: a ring with a chevron and a drive plume (not any faction's emblem).</summary>
    private static void Emblem(Pen pen, float cx, float cy, float r)
    {
        pen.Ring(cx, cy, r - 6, 12, Emb, new Color(14, 18, 22));
        pen.Line(cx - 38, cy + 32, cx + 1, cy - 50, 16, Emb);
        pen.Line(cx + 38, cy + 32, cx - 1, cy - 50, 16, Emb);
        Tri(pen, cx, cy + 50, 18, 20, (float)Math.PI, Cy);
    }

    private static void Footer(Pen pen, float x0, float x1, float y)
    {
        pen.Rect(x0, y - 6, 120, 12, Rule);
        pen.Dot(x0 + 138, y, 8, Rule);
        pen.Rect(x0 + 156, y - 6, x1 - x0 - 156, 12, Rule);
    }

    private static void Monitor(Pen pen, DriveStatus.Data d, float fx0, float fy0, float ly0, float ly1, string warn, int level, double t)
    {
        float fx1 = fx0 + 420, fy1 = ly1 + 90;
        // the frame, its top-left corner cut
        pen.Rect(fx0 + 2, fy0 + 40, 416, fy1 - fy0 - 42, Panel);
        pen.Rect(fx0 + 40, fy0 + 2, 378, 40, Panel);
        for (float yy = fy0 + 2; yy < fy0 + 40; yy += 2)
        {
            float xs = fx0 + 40 - (yy + 2 - fy0) + 2;
            pen.Rect(xs, yy, fx0 + 41 - xs, 2, Panel);
        }
        pen.Line(fx0, fy0 + 40, fx0 + 40, fy0, 2, Yel); pen.Line(fx0 + 40, fy0, fx1, fy0, 2, Yel);
        pen.Line(fx1, fy0, fx1, fy1, 2, Yel); pen.Line(fx1, fy1, fx0, fy1, 2, Yel); pen.Line(fx0, fy1, fx0, fy0 + 40, 2, Yel);
        pen.Text("REACTION AND DRIVE MONITOR  v1.0", fx0 + 210, fy0 + 22, 17, Yel, Align.Center, false);
        pen.Line(fx0 + 30, fy0 + 52, fx0 + 390, fy0 + 52, 1.5f, YelD); pen.Line(fx0 + 360, fy0 + 58, fx0 + 390, fy0 + 58, 1, YelD);

        Ladder(pen, fx0 + 40, ly0, ly1, d.Water, d.Electric ? "BATTERY" : "REACTION MASS", float.IsNaN(d.Water) ? (d.Electric ? "NO BATTERIES" : "NO TANKS") : d.Electric ? Orange.Pct(d.Water) : Vol(d.WaterL), 0.1f);
        float bat = AvgBat(d);
        Ladder(pen, fx0 + 150, ly0, ly1, bat, "BATTERY", float.IsNaN(bat) ? "NO BATTERIES" : d.Stored.ToString("0.0", ReactorApp.C) + " MWh", 0.2f);

        // the warning strip: letters down the middle, blinking when there's a problem
        bool on = level == 0 || (int)(t * 2) % 2 == 0;
        var wc = level == 3 ? Red : level == 2 ? Amb : Cy;
        if (!on) wc = Mix(wc, Panel, 0.6f);
        float step = Math.Min(17, (ly1 - ly0 - 10) / Math.Max(1, warn.Length));
        for (int i = 0; i < warn.Length; i++)
            if (warn[i] != ' ') pen.Text(warn[i].ToString(), fx0 + 262, ly0 + 4 + i * step, Math.Min(14, step * 0.95f), wc, Align.Center, false);

        // reactor output: 16 cells coloured by height, lit up to the load
        float x0 = fx0 + 285, x1 = fx0 + 395;
        int n = 16;
        float ch = (ly1 - ly0) / n;
        float load = float.IsNaN(d.Reac) ? 0 : d.Reac;
        for (int k = 0; k < n; k++)
        {
            float yy = ly1 - (k + 1) * ch, f = k / (float)(n - 1);
            var c = f < 0.55f ? Cy : f < 0.75f ? Mix(Cy, Yel, (f - 0.55f) / 0.2f) : f < 0.88f ? Mix(Yel, Amb, (f - 0.75f) / 0.13f) : Red;
            bool lit = k < load * n - 0.01f;
            pen.Rect(x0, yy + 3, x1 - x0, ch - 6, lit ? c : Mix(c, Panel, 0.85f));
            pen.Box(x0, yy + 3, x1, yy + ch - 3, 1.4f, Cell);
        }
        pen.Line(x0 - 5, ly1 + 10, x1 + 5, ly1 + 10, 1.5f, Gry);
        pen.Text("REACTOR", (x0 + x1) / 2, ly1 + 20, 14, Gry, Align.Center, false);
        pen.Text(float.IsNaN(d.Reac) ? "NO REACTOR" : "OUTPUT " + (int)Math.Round(d.Reac * 100) + "%", (x0 + x1) / 2, ly1 + 40, 10, d.Reac > 0.88f ? Red : Cy, Align.Center);

        // the band under the ladders: water and how long it lasts at this burn
        string last = d.Burn > 0.001 ? Time(d.WaterL / d.Burn) + " AT THIS BURN" : "NOT BURNING";
        pen.Line(fx0 + 20, ly1 + 60, fx0 + 250, ly1 + 60, 1, Gry); pen.Line(fx0 + 250, ly1 + 60, fx0 + 270, ly1 + 80, 1, Gry);
        pen.Line(fx0 + 20, ly1 + 80, fx0 + 270, ly1 + 80, 1, Gry);
        pen.Text("BURN " + (d.Burn > 0.001 ? d.Burn.ToString("0.0", ReactorApp.C) + " L/s" : "0") + "  //  " + last, fx0 + 140, ly1 + 64, 9, Gry, Align.Center, false);
    }

    /// <summary>A tank ladder: 22 cells from the bottom, cyan fading to grey near empty, with markers at 75%, the level and the reserve.</summary>
    private static void Ladder(Pen pen, float x, float y0, float y1, float frac, string label, string amount, float reserve)
    {
        const int n = 22;
        const float w = 56;
        float ch = (y1 - y0) / n;
        bool none = float.IsNaN(frac);
        if (none) frac = 0;
        for (int k = 0; k < n; k++)
        {
            float yy = y1 - (k + 1) * ch;
            bool on = k < frac * n - 0.01f;
            var c = Mix(Gry, Cy, Math.Min(1, k / 7f));
            if (on && frac < reserve) c = Amb;
            pen.Rect(x, yy + 2, w, ch - 4, on ? c : new Color(14, 16, 18));
            pen.Box(x, yy + 2, x + w, yy + ch - 2, 1.4f, on ? c : none ? Gry : Cell);
            if (k % 3 == 1) { pen.Text("+", x - 14, yy + ch / 2 - 4, 7, Gry, Align.Center); pen.Text("+", x + w + 14, yy + ch / 2 - 4, 7, Gry, Align.Center); }
        }
        float mx = x + w + 30;
        pen.Ring(mx, y1 - 0.75f * (y1 - y0), 8, 2.5f, Cy, CyD);
        pen.Dot(mx, y1 - reserve * (y1 - y0), 9, Gry);
        if (!none) pen.Dot(mx, y1 - frac * (y1 - y0), 9, frac < reserve ? Amb : Cy);
        pen.Line(x - 10, y1 + 10, x + w + 40, y1 + 10, 1.5f, Gry);
        pen.Text(label, x + w / 2, y1 + 20, label.Length > 4 ? 11 : 14, Gry, Align.Center, false);
        pen.Text(none ? amount : (int)Math.Round(frac * 100) + "%  " + amount, x + w / 2, y1 + 40, 9, none ? Gry : frac < reserve ? Amb : Cy, Align.Center);
    }

    /// <summary>Status lamps: dim green when fine, cyan when active, amber for a warning, blinking red for an alarm.</summary>
    private static void Lamps(Pen pen, DriveStatus.Data d, float x, float y0, float dy, bool left, double t)
    {
        float bat = AvgBat(d);
        (string, int)[] lamps = left
            ? new[]
            {
                ("DRV", d.DriveCount == 0 ? 0 : d.DrivesDamaged > 0 ? 3 : d.DrivesOn < d.DriveCount ? 2 : d.DrivesLit > 0 ? 1 : 0),
                ("REA", float.IsNaN(d.Reac) ? 2 : d.Reac > 0.97f ? 3 : d.Reac > 0.88f ? 2 : d.Reac > 0.01f ? 1 : 0),
                ("BAT", float.IsNaN(bat) ? 0 : bat < 0.1f ? 3 : bat < 0.25f ? 2 : 0),
                ("MASS", float.IsNaN(d.Water) ? 2 : d.Water < 0.05f ? 3 : d.Water < 0.1f ? 2 : 0),
                ("O2", float.IsNaN(d.O2) ? 0 : d.O2 < 0.05f ? 3 : d.O2 < 0.2f ? 2 : 0),
            }
            : new[]
            {
                ("PWR", float.IsNaN(d.Pwr) ? 0 : d.Pwr > 0.9f ? 2 : 0),
                ("LOAD", float.IsNaN(d.Reac) ? 0 : d.Reac > 0.97f ? 3 : d.Reac > 0.88f ? 2 : 0),
                ("BURN", d.DrivesLit > 0 ? 1 : 0),
                ("INTG", float.IsNaN(d.Integ) ? 0 : d.Integ < 0.9f ? 3 : d.Integ < 0.999f ? 2 : 0),
                ("AXIS", d.DrivesOffAxis > 0 ? 2 : 0),
                ("FEED", d.DriveCount > 0 && !d.HasWater ? 3 : d.DrivesLit > 0 ? 1 : 0),
            };
        for (int i = 0; i < lamps.Length; i++)
        {
            var (name, st) = lamps[i];
            float y = y0 + i * dy;
            var c = st == 3 ? Red : st == 2 ? Amb : st == 1 ? Cy : Grn;
            bool lit = st > 0 && (st < 3 || (int)(t * 2) % 2 == 0);
            ScreenUi.Opens(pen, x, y, 60, 60, ListOf(name, d));
            pen.Text(name, x + 30, y - 16, 7, c, Align.Center);
            pen.Rect(x, y, 60, 60, Mix(c, Bg, 0.75f));
            pen.Box(x, y, x + 60, y + 60, 2.5f, c);
            pen.Box(x + 10, y + 10, x + 50, y + 50, 2, c);
            pen.Rect(x + 18, y + 18, 24, 24, lit ? c : new Color(10, 12, 12));
            pen.Box(x + 18, y + 18, x + 42, y + 42, 1, c);
        }
    }

    /// <summary>The blocks a lamp is about.</summary>
    private static Cat ListOf(string lamp, DriveStatus.Data d)
    {
        switch (lamp)
        {
            case "REA": case "PWR": case "LOAD": return Cat.Reactors;
            case "BAT": return Cat.Batteries;
            case "O2": return Cat.Oxygen;
            case "INTG": return Cat.Damaged;
            case "MASS": case "FEED": return d.Electric ? Cat.Batteries : d.PropGas == "Hydrogen" ? Cat.Hydrogen : Cat.Water;
            default: return Cat.Drives;
        }
    }

    /// <summary>A lamp per fusion drive (up to six; more and the last stands for the rest), lit while it burns.</summary>
    private static void Drives(Pen pen, DriveStatus.Data d, float cx, float y, int perRow, double t)
    {
        int n = Math.Min(6, d.DriveCount);
        pen.Text(d.DriveCount == 0 ? (d.Sdx ? "NO FUSION DRIVES" : "NO MAIN DRIVES") : "DRIVES  " + d.DrivesLit + " OF " + d.DriveCount + " LIT", cx, y, 18, Gry, Align.Center, false);
        for (int i = 0; i < n; i++)
        {
            int r = i / perRow, c = i % perRow, inRow = Math.Min(perRow, n - r * perRow);
            float x = cx - inRow * 36 + c * 72 + 6, yy = y + 32 + r * 64;
            bool lit = i < d.DrivesLit;
            var col = lit ? Cy : Gry;
            pen.Box(x, yy, x + 60, yy + 50, 1.5f, col);
            ScreenUi.Opens(pen, x, yy, 60, 50, Cat.Drives);
            pen.Ring(x + 21, yy + 18, 8, 2, col, lit ? col : Bg);
            pen.Ring(x + 39, yy + 21, 8, 2, col, Bg);
            pen.Ring(x + 29, yy + 35, 10, 2, col, lit ? Mix(col, Bg, 0.5f) : Bg);
            if (i == 5 && d.DriveCount > 6) pen.Text("+" + (d.DriveCount - 5), x + 30, yy + 52, 8, Gry, Align.Center);
        }
    }
}
