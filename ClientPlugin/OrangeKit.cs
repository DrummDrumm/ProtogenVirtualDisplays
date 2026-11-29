using System;
using System.Collections.Generic;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// A ship picture handed over by Damage Control (see VdApi.ShipPictures): white line art, recoloured when it's drawn.
/// Every place in it is a fraction 0-1 of the picture's width and height. No game types, so the preview can draw it.
/// </summary>
internal sealed class ShipPic
{
    public string Hud = "", Lcd = "";
    public float Aspect = 1;
    public int Stamp;
    /// <summary>The box round the drawn ship: the picture is fitted by it, its margins may spill over (they're clear).</summary>
    public (float X, float Y, float W, float H) Content = (0, 0, 1, 1);
    /// <summary>Damage marks; S is 2 damaged, 3 offline, 4 missing.</summary>
    public readonly List<(float X, float Y, float W, float H, int S)> Marks = new List<(float, float, float, float, int)>();
    public readonly List<(string Label, float X, float Y, float W, float H)> Callouts = new List<(string, float, float, float, float)>();
    /// <summary>Where the cells the screen asked about fall, in the order asked.</summary>
    public readonly List<(float X, float Y, float W, float H)> Boxes = new List<(float, float, float, float)>();
}

/// <summary>
/// The orange schematic look (the hull console and power distribution screens): the palette and the parts they're
/// built from, in design units through a Pen. Mirrors the mock-ups: y is a text line's middle, sizes are em sizes.
/// </summary>
internal static class Orange
{
    public static readonly Color Bg = new Color(6, 4, 2), Grid = new Color(26, 13, 5), Or = new Color(245, 120, 30), OrL = new Color(255, 165, 85),
        OrM = new Color(200, 92, 24), OrD = new Color(112, 50, 14), OrH = new Color(168, 96, 42), Dim = new Color(70, 34, 10),
        Wh = new Color(248, 240, 228), Crm = new Color(235, 205, 175), Gry = new Color(150, 140, 130), Blue = new Color(70, 175, 235),
        Red = new Color(235, 72, 30), RedL = new Color(255, 150, 130), Teal = new Color(40, 110, 140), TealD = new Color(22, 62, 80),
        TealT = new Color(180, 230, 245), Brown = new Color(52, 25, 8), BrownL = new Color(90, 45, 14), Lime = new Color(200, 230, 90),
        Hot = new Color(255, 196, 130);

    private const float Fs = 1.2f;

    // ------------------------------------------------------------------ basics

    /// <summary>Text with its middle at y.</summary>
    public static void T(Pen p, string s, float x, float y, float sz, Color c, Align a = Align.Left, bool mono = false)
    {
        if (!string.IsNullOrEmpty(s)) p.Text(s, x, y - sz * Fs * 0.5f, sz * Fs, c, a, mono);
    }

    /// <summary>About how wide a text is.</summary>
    public static float Tw(string s, float sz, bool mono = false) => (s ?? "").Length * sz * Fs * (mono ? 0.55f : 0.5f);

    public static void Fill(Pen p, float x0, float y0, float x1, float y1, Color c) { if (x1 > x0 && y1 > y0) p.Rect(x0, y0, x1 - x0, y1 - y0, c); }

    public static void Frame(Pen p, float x0, float y0, float x1, float y1, Color c, float w = 1, Color? fill = null)
    {
        if (fill.HasValue) Fill(p, x0, y0, x1, y1, fill.Value);
        p.Box(x0, y0, x1, y1, w, c);
    }

    public static void Lines(Pen p, Color c, float w, params float[] xy)
    {
        for (int i = 0; i + 3 < xy.Length; i += 2) p.Line(xy[i], xy[i + 1], xy[i + 2], xy[i + 3], w, c);
    }

    public static void Dashed(Pen p, float x0, float y0, float x1, float y1, Color c, float w = 1, float on = 3, float off = 3)
    {
        float len = (float)Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        if (len < 0.1f) return;
        float dx = (x1 - x0) / len, dy = (y1 - y0) / len;
        for (float s = 0; s < len; s += on + off)
        {
            float e = Math.Min(len, s + on);
            p.Line(x0 + dx * s, y0 + dy * s, x0 + dx * e, y0 + dy * e, w, c);
        }
    }

    /// <summary>The backdrop: a faint grid, as on the mock-ups.</summary>
    public static void Backdrop(Pen p, float w, float h, float step = 40)
    {
        for (float x = step; x < w; x += step) p.Rect(x, 0, 1, h, Grid);
        for (float y = step; y < h; y += step) p.Rect(0, y, w, 1, Grid);
    }

    /// <summary>A short code: the first letter of each word, or the first letters ("LASER ANTENNA" -> "LA").</summary>
    public static string Clip(string s, int n)
    {
        s = (s ?? "").Trim().ToUpperInvariant();
        return s.Length <= n ? s : s.Substring(0, Math.Max(1, n - 1)) + ".";
    }

    // ------------------------------------------------------------------ parts

    public static void Tab(Pen p, float x, float y, float w, float h, string label, float sz = 15)
    {
        Frame(p, x, y, x + w, y + h, Or, 1.5f, OrM);
        T(p, label, x + w / 2, y + h / 2 + 1, sz, Crm, Align.Center);
    }

    /// <summary>A round gauge: f 0-1 over 270 degrees from bottom left; red needle when hot.</summary>
    public static void Dial(Pen p, float cx, float cy, float r, float f, bool hot = false)
    {
        p.Dot(cx, cy, r, Mix(OrD, new Color(150, 75, 20), 0.15f));
        p.Dot(cx, cy, r * 0.75f, Mix(OrD, new Color(150, 75, 20), 0.45f));
        p.Dot(cx, cy, r * 0.45f, Mix(OrD, new Color(150, 75, 20), 0.8f));
        p.Arc(cx, cy, r, 0, 360, 1.5f, Or, 12);
        for (int deg = 0; deg < 360; deg += 30)
        {
            double a = MathHelper.ToRadians((double)deg);
            p.Line(cx + (r - 7) * (float)Math.Cos(a), cy + (r - 7) * (float)Math.Sin(a), cx + (r - 2) * (float)Math.Cos(a), cy + (r - 2) * (float)Math.Sin(a), 1, OrL);
        }
        if (float.IsNaN(f)) f = 0;
        double n = MathHelper.ToRadians(135 + 270 * (double)MathHelper.Clamp(f, 0, 1));
        p.Line(cx, cy, cx + (r + 4) * (float)Math.Cos(n), cy + (r + 4) * (float)Math.Sin(n), 3.5f, hot ? Red : new Color(255, 90, 40));
        p.Dot(cx, cy, 5, OrL);
    }

    /// <summary>A power block marker: a rounded square with a lightning bolt.</summary>
    public static void Bolt(Pen p, float x, float y, float s, Color c)
    {
        Frame(p, x, y, x + s, y + s, c, Math.Max(1.5f, s / 22), Mix(c, Bg, 0.55f));
        float k = s / 56, w = Math.Max(2, 5 * k);
        p.Line(x + 34 * k, y + 9 * k, x + 20 * k, y + 30 * k, w, OrL);
        p.Line(x + 18 * k, y + 30 * k, x + 38 * k, y + 25 * k, w, OrL);
        p.Line(x + 36 * k, y + 25 * k, x + 23 * k, y + 48 * k, w, OrL);
    }

    /// <summary>Groups of 2x2 lamps; pattern is a string of 1/0, four per group.</summary>
    public static void Matrix(Pen p, float x, float y, string pattern, float cell = 7, float gap = 3)
    {
        for (int i = 0; i < pattern.Length; i++)
        {
            int g = i / 4, j = i % 4;
            float gx = x + g * (2 * cell + gap + 8), cx = gx + (j % 2) * (cell + gap), cy = y + (j / 2) * (cell + gap);
            if (pattern[i] == '1') p.Rect(cx, cy, cell, cell, Or);
            else p.Box(cx, cy, cx + cell, cy + cell, 1, Or);
        }
    }

    /// <summary>A big code ("D1") with a lamp matrix, three small lines, and an underline with a step.</summary>
    public static void IdRow(Pen p, float x, float y, string big, string pattern, string[] labels, float w = 260, bool hot = false)
    {
        T(p, big, x, y, 30, hot ? RedL : Wh);
        Matrix(p, x + 56, y - 9, pattern);
        for (int i = 0; i < labels.Length && i < 3; i++) T(p, labels[i], x + w - 52, y - 10 + i * 9, 6, Crm, Align.Left, true);
        Lines(p, hot ? Red : Or, 1.5f, x, y + 22, x + w - 30, y + 22, x + w - 16, y + 12, x + w, y + 12);
    }

    /// <summary>Two dials in a rounded frame with tabs over them, a label between and a lamp with a line under each.</summary>
    public static void SignalBox(Pen p, float x, float y, float w, string l1, string l2, float f1, float f2, string mid, bool hot1, bool hot2, string foot1, string foot2)
    {
        p.Box(x, y + 14, x + w, y + 110, 1, new Color(200, 190, 180));
        Tab(p, x + 10, y, 76, 24, l1, 12); Tab(p, x + w - 86, y, 76, 24, l2, 12);
        Dial(p, x + 48, y + 66, 30, f1, hot1);
        Dial(p, x + w - 48, y + 66, 30, f2, hot2);
        p.Box(x + w / 2 - 46, y + 54, x + w / 2 + 46, y + 76, 1, Or);
        T(p, mid, x + w / 2, y + 65, 8, OrL, Align.Center);
        Frame(p, x + 66, y + 104, x + 78, y + 116, Blue, 1, Mix(Blue, Bg, 0.4f));
        T(p, foot1, x + 84, y + 110, 6, Gry, Align.Left, true);
        Frame(p, x + w - 78, y + 104, x + w - 66, y + 116, Red, 1, Mix(Red, Bg, 0.4f));
        T(p, foot2, x + w - 84, y + 110, 6, Gry, Align.Right, true);
    }

    /// <summary>Two words, the first white and the second orange ("DATA PANEL").</summary>
    public static void Heading(Pen p, float x, float y, string a, string b, float sz = 15, bool right = false)
    {
        if (right) { T(p, b, x, y, sz, Or, Align.Right); T(p, a, x - Tw(b, sz) - 8, y, sz, Wh, Align.Right); }
        else { T(p, a, x, y, sz, Wh); T(p, b, x + Tw(a, sz) + 8, y, sz, Or); }
    }

    internal sealed class Row
    {
        public string Title = "", Sub = "", Note = "", Val = "";
        public bool Hl, Bad;
    }

    /// <summary>Shaded rows: a title, two small lines, an arrow pair and a value on the right.</summary>
    public static void DataRows(Pen p, float x, float y, float w, List<Row> rows, int n = 3, float h = 52)
    {
        for (int i = 0; i < n; i++)
        {
            float y0 = y + i * (h + 5);
            var r = i < rows.Count ? rows[i] : null;
            Fill(p, x, y0, x + w, y0 + h, r == null ? Mix(OrD, Bg, 0.6f) : r.Bad ? Mix(Red, Bg, 0.55f) : r.Hl ? OrH : OrD);
            if (r == null) { T(p, "--", x + 8, y0 + h / 2, 11, OrM); continue; }
            T(p, r.Title, x + 6, y0 + 12, 13, Wh);
            T(p, r.Sub, x + 6, y0 + 27, 7, Crm, Align.Left, true);
            T(p, r.Note, x + 6, y0 + 42, 6, Wh);
            float ax = x + w * 0.5f;
            p.Line(ax, y0 + 23, ax + 18, y0 + 23, 1, Wh); p.Line(ax + 12, y0 + 19, ax + 18, y0 + 23, 1, Wh);
            p.Line(ax, y0 + 29, ax + 18, y0 + 29, 1, Wh); p.Line(ax, y0 + 29, ax + 6, y0 + 33, 1, Wh);
            T(p, r.Val, x + w - 10, y0 + h / 2, 14, r.Bad ? RedL : Wh, Align.Right);
        }
        float yb = y + n * (h + 5);
        p.Line(x, yb, x + w, yb, 1, Crm);
        p.Dot(x, yb, 2, Wh); p.Dot(x + w, yb, 2, Wh);
    }

    internal sealed class Ctrl
    {
        public string Key = "", V1 = "", V2 = "", St = "", Lamps = "000000";
        public bool Bad;
    }

    /// <summary>Control rows: a key, two values and a status box on the right (red when bad).</summary>
    public static void CtrlRows(Pen p, float x, float y, float w, List<Ctrl> rows, int n = 2, float h = 40)
    {
        for (int i = 0; i < n; i++)
        {
            float y0 = y + i * (h + 8), wl = w * 0.64f;
            var r = i < rows.Count ? rows[i] : null;
            Fill(p, x, y0, x + wl, y0 + h, r == null ? Mix(OrD, Bg, 0.6f) : OrD);
            if (r == null) { Fill(p, x + wl + 8, y0, x + w, y0 + h, Mix(OrD, Bg, 0.6f)); continue; }
            T(p, r.Key, x + 6, y0 + h / 2, 19, Wh);
            T(p, r.V1, x + 60, y0 + h / 2, 14, Wh);
            T(p, r.V2, x + wl - 8, y0 + h / 2, 14, Wh, Align.Right);
            if (r.Bad) Frame(p, x + wl + 8, y0, x + w, y0 + h, Red, 2, Mix(Red, Bg, 0.3f));
            else Fill(p, x + wl + 8, y0, x + w, y0 + h, OrD);
            T(p, r.St, x + (wl + 8 + w) / 2, y0 + h / 2, 15, Wh, Align.Center);
        }
    }

    /// <summary>A lamp group: a framed label and six lamps on a cross (lamps is a string of 1/0).</summary>
    public static void Squares(Pen p, float x, float y, string label, string lamps, Color c)
    {
        p.Box(x, y, x + 30, y + 22, 1, c); T(p, label, x + 15, y + 11, 10, c, Align.Center);
        Lines(p, Lime, 1.5f, x - 4, y + 6, x - 4, y - 4, x + 6, y - 4);
        float gx = x + 52;
        p.Box(gx, y - 6, gx + 62, y + 30, 1, OrM);
        p.Line(gx + 31, y - 6, gx + 31, y + 30, 1, OrM); p.Line(gx, y + 12, gx + 62, y + 12, 1, OrM);
        for (int j = 0; j < 6; j++)
        {
            float sx = gx - 5 + (j % 3) * 31, sy = y - 10 + (j / 3) * 28;
            bool on = j < lamps.Length && lamps[j] == '1';
            Frame(p, sx, sy, sx + 10, sy + 10, Or, 1, on ? Or : OrD);
        }
    }

    /// <summary>A bar graph of the last values (0-1, oldest first); bars over hot are red.</summary>
    public static void Bars(Pen p, float x, float y, float w, float h, IList<float> v, float hot = 2)
    {
        int n = v.Count;
        if (n == 0) return;
        float bw = w / n;
        for (int i = 0; i < n; i++)
        {
            float f = float.IsNaN(v[i]) ? 0 : MathHelper.Clamp(v[i], 0.04f, 1);
            p.Rect(x + i * bw, y + h * (1 - f), bw * 0.6f, h * f, f > hot ? Red : Or);
        }
    }

    /// <summary>Small number rows in three columns: the first in red, the rest orange; one row may be highlit.</summary>
    public static void NumRows(Pen p, float x, float y, IList<(string A, string B, string C)> rows, int hl = -1)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            float yy = y + i * 16;
            if (i == hl) Fill(p, x - 4, yy - 7, x + 160, yy + 7, Mix(Red, Bg, 0.45f));
            T(p, rows[i].A, x, yy, 7, Red, Align.Left, true);
            T(p, rows[i].B, x + 104, yy, 7, OrL, Align.Right, true);
            T(p, rows[i].C, x + 156, yy, 7, OrL, Align.Right, true);
        }
    }

    /// <summary>A thin progress bar with its label and value over it and a 0-100 scale with a pointer under it.</summary>
    public static void Progress(Pen p, float x, float y, float w, float f, string label, string val, bool hot = false)
    {
        if (float.IsNaN(f)) f = 0;
        f = MathHelper.Clamp(f, 0, 1);
        T(p, label, x, y - 10, 6, Gry, Align.Left, true); T(p, val, x + w, y - 10, 6, hot ? RedL : Gry, Align.Right, true);
        Frame(p, x, y, x + w, y + 8, Or, 1, Dim);
        Fill(p, x, y, x + w * f, y + 8, hot ? Red : OrM);
        Lines(p, Crm, 1, x, y + 14, x, y + 18, x + w, y + 18, x + w, y + 14);
        T(p, "0", x - 4, y + 18, 5, Crm, Align.Right, true); T(p, "100", x + w + 4, y + 18, 5, Crm, Align.Left, true);
        p.Line(x + w * f, y + 13, x + w * f, y + 19, 3, Wh);
    }

    public static void Brackets(Pen p, float x0, float y0, float x1, float y1, Color c, float n = 22)
    {
        p.Line(x0, y0, x0 + n, y0, 2, c); p.Line(x0, y0, x0, y0 + n, 2, c);
        p.Line(x1, y0, x1 - n, y0, 2, c); p.Line(x1, y0, x1, y0 + n, 2, c);
        p.Line(x0, y1, x0 + n, y1, 2, c); p.Line(x0, y1, x0, y1 - n, 2, c);
        p.Line(x1, y1, x1 - n, y1, 2, c); p.Line(x1, y1, x1, y1 - n, 2, c);
    }

    /// <summary>A leader from (x, y) out to a label at (lx, ly): side +1 labels to the right, -1 to the left.</summary>
    public static void Callout(Pen p, float x, float y, float lx, float ly, string lab, string sub, int side, Color c)
    {
        Lines(p, c, 1, x, y, x + side * 16, y, lx, ly);
        p.Dot(x, y, 2.5f, c);
        var a = side > 0 ? Align.Left : Align.Right;
        float ex = lx + side * 6;
        T(p, lab, ex, ly - 6, 10, c == Red ? RedL : Wh, a);
        T(p, sub, ex, ly + 7, 6, c, a, true);
    }

    /// <summary>A thick ring filled to f with the percentage in it and a label under a bracket.</summary>
    public static void Donut(Pen p, float cx, float cy, float r, float f, string lab, bool hot = false)
    {
        if (float.IsNaN(f)) f = 0;
        f = MathHelper.Clamp(f, 0, 1);
        p.Arc(cx, cy, r, -90, 270, 34, Dim, 10);
        if (f > 0.003f) p.Arc(cx, cy, r, -90, -90 + 360 * f, 36, hot ? Red : Or, 6);
        T(p, (f * 100).ToString("0", C) + "%", cx, cy - 6, 34, Wh, Align.Center);
        Lines(p, Red, 1.5f, cx - 62, cy + 46, cx - 50, cy + 34, cx + 50, cy + 34, cx + 62, cy + 46);
        T(p, lab, cx, cy + 54, 8, Crm, Align.Center);
    }

    /// <summary>A knob: an arc with a pointer at f and a label plate under it.</summary>
    public static void Knob(Pen p, float cx, float cy, float f, string lab, string val, bool hot)
    {
        var c = hot ? Red : Or;
        if (float.IsNaN(f)) f = 0;
        p.Arc(cx, cy, 16, -60, 240, 2.5f, c, 10);
        double a = MathHelper.ToRadians(-90 + (MathHelper.Clamp(f, 0, 1) - 0.5) * 300);
        p.Line(cx, cy, cx + 14 * (float)Math.Cos(a), cy + 14 * (float)Math.Sin(a), 2.5f, c);
        Fill(p, cx - 20, cy + 28, cx + 20, cy + 44, TealD); T(p, lab, cx, cy + 36, 8, new Color(140, 200, 220), Align.Center);
        T(p, val, cx, cy + 54, 7, hot ? RedL : OrL, Align.Center, true);
    }

    /// <summary>A relay: a teal title plate on a brown box with a bolt, two lines of status under it.</summary>
    public static void Relay(Pen p, float x0, float y0, string title, string l1, string l2, bool hot, bool lit = true)
    {
        const float w = 130;
        Fill(p, x0, y0, x0 + w, y0 + 120, Brown);
        Lines(p, BrownL, 1, x0, y0, x0 + w / 2, y0 + 56, x0 + w, y0);
        Lines(p, BrownL, 1, x0, y0 + 120, x0 + w / 2, y0 + 64, x0 + w, y0 + 120);
        Fill(p, x0 + 6, y0 - 14, x0 + w - 6, y0 + 20, Teal);
        T(p, title, x0 + w / 2, y0 + 3, 13, new Color(215, 240, 250), Align.Center);
        Bolt(p, x0 + 34, y0 + 36, 62, hot ? Red : lit ? Or : OrD);
        T(p, l1, x0 + w / 2, y0 + 136, 12, hot ? RedL : Or, Align.Center);
        T(p, l2, x0 + w / 2, y0 + 150, 8, Red, Align.Center);
    }

    /// <summary>A square key on the left rail: kind 0 blue, 1 orange, 2 outline; a short code in it, a corner flag.</summary>
    public static void Key(Pen p, float x, float y, float s, int kind, string code, bool lit)
    {
        var c = kind == 0 ? new Color(40, 170, 230) : Or;
        if (kind == 2) Frame(p, x, y, x + s, y + s, c, 2, Mix(c, Bg, 0.85f));
        else Frame(p, x, y, x + s, y + s, Mix(c, Wh, 0.2f), 1.5f, lit ? c : Mix(c, Bg, 0.6f));
        Lines(p, lit ? Lime : Mix(Lime, Bg, 0.6f), 2, x - 4, y + 10, x - 4, y - 4, x + 10, y - 4);
        T(p, code, x + s / 2, y + s / 2, s * 0.34f, kind == 2 ? c : Wh, Align.Center);
    }

    // ------------------------------------------------------------------ the ship picture

    /// <summary>Where a picture landed: its centre, its unturned size and its turn, in design units.</summary>
    internal struct Placed
    {
        public bool Ok;
        public float Cx, Cy, Sw, Sh, Rot;
        /// <summary>The ship's box in the picture.</summary>
        public (float X, float Y, float W, float H) C0;

        public (float X, float Y) At(float fx, float fy)
        {
            float u = (fx - 0.5f) * Sw, v = (fy - 0.5f) * Sh;
            double co = Math.Cos(Rot), si = Math.Sin(Rot);
            return (Cx + (float)(u * co - v * si), Cy + (float)(u * si + v * co));
        }

        public (float X0, float Y0, float X1, float Y1) Box(float x, float y, float w, float h)
        {
            var a = At(x, y); var b = At(x + w, y + h);
            return (Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        }

        /// <summary>The drawn ship's box on the screen.</summary>
        public (float X0, float Y0, float X1, float Y1) Bounds => Box(C0.X, C0.Y, C0.W, C0.H);
    }

    private static float Fit(float a, float b) => a <= 0 || b <= 0 ? 0 : Math.Min(a / b, b / a);

    /// <summary>
    /// The ship picture in the area, recoloured: the line art tinted orange, then again in cream, faint, so the
    /// brightest lines come out pale. It's turned a quarter when that fills the area better. Damage marks in red.
    /// </summary>
    public static Placed Ship(Pen p, ShipPic pic, float x0, float y0, float x1, float y1, Color? tint = null, Color? glow = null)
    {
        var r = new Placed();
        if (pic == null || pic.Aspect <= 0.01f || string.IsNullOrEmpty(pic.Hud) && string.IsNullOrEmpty(pic.Lcd)) return r;
        var cb = pic.Content;
        if (cb.W <= 0.001f || cb.H <= 0.001f) cb = (0, 0, 1, 1);
        float w = x1 - x0, h = y1 - y0, area = w / h, ca = pic.Aspect * cb.W / cb.H;
        bool turn = Fit(1 / ca, area) > Fit(ca, area) + 0.05f;
        float fa = turn ? 1 / ca : ca;
        float fw = Math.Min(w, h * fa), fh = fw / fa;
        // the ship's own size unturned, then the whole picture's
        float cw = turn ? fh : fw, ch = turn ? fw : fh;
        r.Ok = true; r.Rot = turn ? -(float)(Math.PI / 2) : 0;
        r.Sw = cw / cb.W; r.Sh = ch / cb.H;
        r.C0 = cb;
        // the picture's centre, so the ship's centre lands in the area's
        float u = (cb.X + cb.W / 2 - 0.5f) * r.Sw, v = (cb.Y + cb.H / 2 - 0.5f) * r.Sh;
        double co = Math.Cos(r.Rot), si = Math.Sin(r.Rot);
        r.Cx = (x0 + x1) / 2 - (float)(u * co - v * si); r.Cy = (y0 + y1) / 2 - (float)(u * si + v * co);
        float k = p.K;
        p.P.Image(pic.Hud, pic.Lcd, p.X + r.Cx * k, p.Y + r.Cy * k, r.Sw * k, r.Sh * k, r.Rot, tint ?? Or);
        p.P.Image(pic.Hud, pic.Lcd, p.X + r.Cx * k, p.Y + r.Cy * k, r.Sw * k, r.Sh * k, r.Rot, glow ?? A(Hot, 0.4f));
        foreach (var m in pic.Marks)
        {
            if (m.S < 2) continue;
            var b = r.Box(m.X, m.Y, m.W, m.H);
            var c = m.S == 2 ? Mix(Red, OrL, 0.35f) : Red;
            Fill(p, b.X0, b.Y0, b.X1, b.Y1, A(c, 0.3f));
            p.Box(b.X0 - 1, b.Y0 - 1, b.X1 + 1, b.Y1 + 1, m.S == 4 ? 2 : 1.2f, c);
        }
        return r;
    }

    /// <summary>What to show where there's no picture: why, in the middle of the area.</summary>
    public static void NoShip(Pen p, float x0, float y0, float x1, float y1, string why)
    {
        float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
        Dashed(p, cx - 60, cy - 120, cx + 60, cy - 120, OrM); Dashed(p, cx - 60, cy + 120, cx + 60, cy + 120, OrM);
        Dashed(p, cx - 60, cy - 120, cx - 60, cy + 120, OrM); Dashed(p, cx + 60, cy - 120, cx + 60, cy + 120, OrM);
        T(p, "NO SHIP PICTURE", cx, cy - 10, 11, Or, Align.Center);
        T(p, why, cx, cy + 10, 6, OrM, Align.Center, true);
    }

    /// <summary>
    /// Labels down both sides of the picture for places in it (centre x, y in design units): left of the picture's
    /// middle to the left column, the rest right, kept apart by gap.
    /// </summary>
    public static void Labels(Pen p, List<(float X, float Y, string Lab, string Sub, Color C)> at, float mid, float lx, float rx, float top, float bot, float gap = 30)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var list = new List<(float X, float Y, string Lab, string Sub, Color C)>();
            foreach (var a in at) if (side < 0 ? a.X < mid : a.X >= mid) list.Add(a);
            list.Sort((u, v) => u.Y.CompareTo(v.Y));
            float last = top - gap;
            var ys = new float[list.Count];
            for (int i = 0; i < list.Count; i++) { ys[i] = Math.Max(Math.Max(top, list[i].Y), last + gap); last = ys[i]; }
            // pushed past the bottom: walk back up
            float over = list.Count > 0 ? ys[list.Count - 1] - bot : 0;
            if (over > 0) for (int i = list.Count - 1; i >= 0; i--) { float lim = i == list.Count - 1 ? bot : ys[i + 1] - gap; ys[i] = Math.Min(ys[i], lim); }
            for (int i = 0; i < list.Count; i++)
                Callout(p, list[i].X, list[i].Y, side < 0 ? lx : rx, ys[i], list[i].Lab, list[i].Sub, side, list[i].C);
        }
    }

    // ------------------------------------------------------------------ numbers

    public static string Pct(float f) => float.IsNaN(f) ? "--" : (f * 100).ToString("0", C) + "%";

    /// <summary>Power in MW, from the game's MW.</summary>
    public static string MW(double mw) => double.IsNaN(mw) ? "--" : mw >= 100 ? mw.ToString("0", C) + " MW" : mw >= 1 ? mw.ToString("0.0", C) + " MW" : (mw * 1000).ToString("0", C) + " kW";

    public static string Force(double n) => n >= 1e6 ? (n / 1e6).ToString("0.0", C) + " MN" : n >= 1e3 ? (n / 1e3).ToString("0", C) + " kN" : n.ToString("0", C) + " N";

    public static string Mass(double kg) => kg >= 1e6 ? (kg / 1e6).ToString("0.0", C) + " kt" : kg >= 1e3 ? (kg / 1e3).ToString("0.0", C) + " t" : kg.ToString("0", C) + " kg";

    public static string Dist(double m) => m >= 1000 ? (m / 1000).ToString("0.0", C) + " km" : m.ToString("0", C) + " m";

    public static string Vol(double l) => l >= 1000 ? (l / 1000).ToString(l < 100000 ? "0.0" : "0", C) + " kL" : l.ToString("0", C) + " L";

    /// <summary>A ring of recent values, oldest first when read.</summary>
    internal sealed class History
    {
        private readonly float[] v;
        private int n, at;
        public History(int size) { v = new float[size]; }
        public void Add(float x) { v[at] = x; at = (at + 1) % v.Length; if (n < v.Length) n++; }
        public List<float> Last(int count)
        {
            var list = new List<float>();
            for (int i = Math.Max(0, n - count); i < n; i++) list.Add(v[(at - n + i + v.Length * 2) % v.Length]);
            while (list.Count < count) list.Insert(0, 0);
            return list;
        }
    }
}
