using System;
using System.Collections.Generic;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The reaction-mass feed slate, after the grey slate console in the show with its red view above: the ship's picture
/// from Damage Control in red with the drives marked; under it, a navy slate with a gold title, the burn and how long
/// the water lasts at it, four green columns (water, oxygen, thrust, drive integrity), a flow tree from the tanks
/// through the feed to each drive (a knob along each lead shows its thrust) and to each water tank (its fill, and
/// whether it's set to stockpile), and lamps along the bottom. The red view is also an app on its own. The reading is
/// in FeedControlRead.cs; this file draws only, so the preview can run it.
/// </summary>
internal static partial class FeedControl
{
    internal sealed class Leaf
    {
        public string Label = "", Sub = "";
        /// <summary>Where the knob sits along the lead, 0-1 (thrust, or fill).</summary>
        public float V = float.NaN;
        /// <summary>0 off or idle, 1 working (lit, filling), 2 caution (stockpile, low), 3 bad (damaged, off axis).</summary>
        public int State;
    }

    internal sealed class Data
    {
        public double ReadAt = -100, SlowAt = -100;
        public string Ship = "";
        public float Water = float.NaN, O2 = float.NaN, Thr, Integ = float.NaN;
        public double WaterL, Burn;
        /// <summary>The propellant's label (H2O, H2...); electric drives: BAT, with WaterL the batteries' MJ and Burn the MW drawn.</summary>
        public string Prop = "H2O";
        public bool Electric;
        public int DriveCount, DrivesLit, DrivesOn, Damaged, OffAxis, Tanks, Stock;
        public readonly List<Leaf> Drives = new List<Leaf>(), TankLeaves = new List<Leaf>();
        public ShipPic Pic;
        public string PicWhy = "";
        /// <summary>For each of the picture's Boxes (the drives, in order): lit, and damaged.</summary>
        public readonly List<(bool Lit, bool Bad)> Marks = new List<(bool, bool)>();
    }

    private static readonly Color Bg = new Color(6, 8, 12), Bezel = new Color(112, 122, 132), BezelD = new Color(64, 72, 82), BezelL = new Color(160, 170, 180),
        Screen = new Color(14, 20, 32), Rule = new Color(40, 62, 86), Gold = new Color(228, 196, 78), GoldD = new Color(110, 92, 40),
        Line = new Color(110, 160, 205), LineD = new Color(38, 58, 80), Txt = new Color(190, 205, 222), TxtD = new Color(90, 105, 125),
        Grn = new Color(90, 226, 122), GrnD = new Color(22, 58, 38), Yel = new Color(232, 212, 70), Cyn = new Color(88, 212, 232), Red = new Color(236, 70, 72),
        RedBg = new Color(22, 8, 11), RedL = new Color(238, 78, 96), Pink = new Color(255, 160, 170), Ink = new Color(12, 14, 18);

    private static void T(Pen p, string s, float x, float y, float sz, Color c, Align a = Align.Left, bool mono = true)
    {
        if (!string.IsNullOrEmpty(s)) p.Text(s, x, y - sz * 0.6f, sz * 1.2f, c, a, mono);
    }

    private static string Clip(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : s.Substring(0, n - 1) + ".";
    private static string Pct(float v) => float.IsNaN(v) ? "--" : ((int)Math.Round(v * 100)).ToString(C) + "%";

    /// <summary>How long the water lasts at this burn.</summary>
    public static string Endurance(double litres, double burn)
    {
        if (burn <= 0.0001) return litres > 0 ? "IDLE" : "--";
        double s = litres / burn;
        if (s >= 360000) return "99H+";
        int h = (int)(s / 3600), m = (int)(s % 3600 / 60), sec = (int)(s % 60);
        return h > 0 ? h + "H " + m.ToString("00", C) + "M" : m + "M " + sec.ToString("00", C) + "S";
    }

    private static Color StateCol(int s) => s == 3 ? Red : s == 2 ? Yel : s == 1 ? Grn : TxtD;

    // ------------------------------------------------------------------ the slate with the view above

    /// <summary>
    /// Into W x H (letterboxed): on a tall screen the 800 x 1200 design, the red view on top and the slate under it, as in
    /// the show; on a wide one the 1420 x 780 design, the view beside the slate.
    /// </summary>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        bool wide = W > H * 1.05f;
        float dw = wide ? 1420 : 800, dh = wide ? 780 : 1200;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        if (wide)
        {
            Housing(pen, 10, 10, 636, 770);
            View(pen, d, 32, 32, 614, 748, t);
            Housing(pen, 650, 10, 1410, 770);
            Slate(pen, d, 672, 32, 1388, 746, t);
            return;
        }
        Housing(pen, 150, 14, 650, 410);
        View(pen, d, 172, 36, 628, 388, t);
        Housing(pen, 20, 428, 780, 1186);
        Slate(pen, d, 42, 450, 758, 1164, t);
    }

    /// <summary>A grey bezel round a screen: lighter top edge, darker bottom, screws in the corners.</summary>
    private static void Housing(Pen p, float x0, float y0, float x1, float y1)
    {
        p.Rect(x0, y0, x1 - x0, y1 - y0, Bezel);
        p.Rect(x0, y0, x1 - x0, 4, BezelL);
        p.Rect(x0, y1 - 6, x1 - x0, 6, BezelD);
        p.Rect(x1 - 6, y0, 6, y1 - y0, BezelD);
        foreach (var (sx, sy) in new[] { (x0 + 10, y0 + 10), (x1 - 12, y0 + 10), (x0 + 10, y1 - 12), (x1 - 12, y1 - 12) })
        {
            p.Dot(sx, sy, 4, BezelD); p.Dot(sx, sy, 2, BezelL);
        }
    }

    private static void Slate(Pen p, Data d, float x0, float y0, float x1, float y1, double t)
    {
        p.Rect(x0, y0, x1 - x0, y1 - y0, Screen);
        // title and rule
        T(p, "MASS FEED CONTROL", x0 + 28, y0 + 32, 20, Gold, Align.Left, false);
        T(p, Clip(d.Ship.ToUpperInvariant(), 22), x1 - 50, y0 + 32, 8, TxtD, Align.Right);
        p.Rect(x0 + 20, y0 + 56, x1 - x0 - 70, 3, Rule);
        p.Rect(x0 + 20, y0 + 62, x1 - x0 - 70, 1, LineD);
        // three amber markers down the right edge: feed, low water, damage
        bool feed = d.WaterL > 0, low = !float.IsNaN(d.Water) && d.Water < 0.1f, bad = d.Damaged + d.OffAxis > 0;
        bool blink = ((int)(t * 2)) % 2 == 0;
        var marks = new[] { (feed, Gold), (low && blink, Red), (bad, Red) };
        for (int i = 0; i < 3; i++) p.Rect(x1 - 24, y0 + 80 + i * 34, 10, 26, marks[i].Item1 ? marks[i].Item2 : GoldD);

        // ---- the burn block (yellow) and the endurance block (cyan)
        float bx = x0 + 28, by = y0 + 88;
        T(p, "BURN", bx, by + 20, 8, TxtD);
        T(p, "ENDR", bx, by + 64, 8, TxtD);
        bool burning = d.Burn > 0.0001;
        p.Rect(bx + 54, by, 130, 40, burning ? Yel : GoldD);
        T(p, !burning ? "IDLE" : d.Electric ? ReactorApp.Power((float)d.Burn) : d.Burn.ToString(d.Burn < 10 ? "0.0" : "0", C) + " L/S", bx + 119, by + 20, 10, Ink, Align.Center);
        p.Rect(bx + 54, by + 44, 130, 40, d.WaterL > 0 ? Cyn : LineD);
        T(p, Endurance(d.WaterL, d.Burn), bx + 119, by + 64, 10, Ink, Align.Center);
        p.Box(bx + 50, by - 4, bx + 188, by + 88, 1, LineD);

        // ---- the four green columns
        var cols = new (string L, float V, bool Low)[]
        {
            (d.Prop, d.Water, low), ("O2", d.O2, !float.IsNaN(d.O2) && d.O2 < 0.2f), ("THR", d.Thr, false), ("INT", d.Integ, !float.IsNaN(d.Integ) && d.Integ < 0.9f),
        };
        float cy0 = y0 + 230, cy1 = y1 - 110;
        for (int i = 0; i <= 4; i++) T(p, (100 - i * 25).ToString(C), bx + 26, cy0 + (cy1 - cy0) * i / 4f, 7, TxtD, Align.Right);
        for (int i = 0; i < 4; i++)
        {
            float cx = bx + 44 + i * 40;
            var c = cols[i];
            int n = 26, lit = float.IsNaN(c.V) ? 0 : (int)Math.Round(MathHelper.Clamp(c.V, 0, 1) * n);
            float h = (cy1 - cy0) / n;
            for (int j = 0; j < n; j++)
            {
                Color on = c.Low ? Yel : j < 3 && lit <= 6 ? Yel : Grn;
                p.Rect(cx, cy1 - (j + 1) * h + 1.5f, 24, h - 3, j < lit ? on : GrnD);
            }
            T(p, Pct(c.V), cx + 12, cy0 - 14, 7, c.Low ? Yel : Txt, Align.Center);
            T(p, c.L, cx + 12, cy1 + 14, 8, c.Low ? Yel : Txt, Align.Center);
        }

        // ---- the flow tree: the tanks feed the drives (top) and hold the water (bottom)
        float tx = x0 + 250;
        Node(p, tx, y0 + 92, d.Electric ? "BATTERY" : "TANKS", d.Electric ? Pct(d.Water) : d.Tanks + " · " + Vol(d.WaterL), d.WaterL > 0 ? Line : TxtD);
        Node(p, tx + 120, y0 + 150, "FEED", !burning ? "IDLE" : d.Electric ? ReactorApp.Power((float)d.Burn) : d.Burn.ToString("0.0", C) + " L/S", burning ? Grn : Line);
        p.Line(tx + 80, y0 + 92, tx + 100, y0 + 92, 1.5f, Line);
        p.Line(tx + 100, y0 + 92, tx + 100, y0 + 150, 1.5f, Line);
        p.Line(tx + 100, y0 + 150, tx + 120, y0 + 150, 1.5f, Line);
        float busX = tx + 236;
        int nd = Math.Min(6, d.Drives.Count);
        float dTop = y0 + 120, dStep = 44;
        p.Line(tx + 200, y0 + 150, busX, y0 + 150, 1.5f, Line);
        if (nd > 0) p.Line(busX, dTop + 12, busX, dTop + (nd - 1) * dStep + 12, 1.5f, Line);
        else T(p, "NO DRIVES", busX + 10, y0 + 150, 8, TxtD);
        int dt = ScreenUi.Scroll(p, "drives", busX, dTop - 16, x1 - 28, dTop + nd * dStep, d.Drives.Count, nd);
        for (int i = 0; i < nd; i++) Lead(p, busX, x1 - 40, dTop + i * dStep + 12, d.Drives[dt + i], t);
        if (d.Drives.Count > dt + nd) T(p, "+" + (d.Drives.Count - dt - nd) + " MORE", x1 - 40, dTop + nd * dStep + 4, 7, TxtD, Align.Right);

        float sy = Math.Max(y0 + 330, dTop + Math.Max(1, nd) * dStep + 60);
        Node(p, tx, sy, "STORE", d.Electric ? "POWER" : d.Tanks == 0 ? "NO TANKS" : Pct(d.Water) + (d.Stock > 0 ? " · " + d.Stock + " STOCK" : ""), d.Tanks > 0 ? Line : TxtD);
        p.Line(tx + 40, y0 + 134, tx + 40, sy - 13, 1.5f, LineD);
        int nt = Math.Min(Math.Max(0, (int)((y1 - 70 - (sy + 40)) / dStep) + 1), Math.Min(6, d.TankLeaves.Count));
        float sBus = tx + 110, sTop = sy + 40;
        if (nt > 0)
        {
            p.Line(tx + 80, sy, sBus, sy, 1.5f, Line);
            p.Line(sBus, sy, sBus, sTop + (nt - 1) * dStep, 1.5f, Line);
        }
        int tt = ScreenUi.Scroll(p, "tanks", sBus, sTop - 24, x1 - 28, sTop + nt * dStep - 12, d.TankLeaves.Count, nt);
        for (int i = 0; i < nt; i++) Lead(p, sBus, x1 - 40, sTop + i * dStep, d.TankLeaves[tt + i], t);
        if (d.TankLeaves.Count > tt + nt) T(p, "+" + (d.TankLeaves.Count - tt - nt) + " MORE", x1 - 40, sTop + nt * dStep - 8, 7, TxtD, Align.Right);

        // ---- the lamps along the bottom
        var lamps = new (string L, bool On, Color C)[]
        {
            ("LIT " + d.DrivesLit + "/" + d.DriveCount, d.DrivesLit > 0, Grn), ("ON " + d.DrivesOn, d.DrivesOn > 0, Gold), ("AXIS", d.OffAxis == 0 && d.DriveCount > 0, Gold),
            ("DMG " + d.Damaged, d.Damaged > 0, Red), ("STOCK " + d.Stock, d.Stock > 0, Yel), ("LOW", low, Red),
        };
        float lw = (x1 - x0 - 56 - 5 * 8) / 6f;
        for (int i = 0; i < 6; i++)
        {
            float lx = x0 + 28 + i * (lw + 8), ly = y1 - 50;
            ScreenUi.Opens(p, lx, ly, lw, 28, i < 3 ? Cat.Drives : i == 3 ? Cat.Damaged : d.Electric ? Cat.Batteries : d.Prop == "WATER" ? Cat.Water : Cat.Hydrogen);
            var l = lamps[i];
            if (l.On) p.Rect(lx, ly, lw, 28, l.C);
            p.Box(lx, ly, lx + lw, ly + 28, 1.2f, l.On ? l.C : GoldD);
            T(p, l.L, lx + lw / 2, ly + 14, 7, l.On ? Ink : GoldD, Align.Center);
        }
    }

    private static string Vol(double l) => l >= 1e6 ? (l / 1e6).ToString("0.0", C) + " ML" : l >= 1000 ? (l / 1000).ToString("0.0", C) + " KL" : l.ToString("0", C) + " L";

    /// <summary>A labelled node: a small box with its name, and a line of detail under it.</summary>
    private static void Node(Pen p, float x, float y, string label, string sub, Color c)
    {
        p.Rect(x, y - 13, 80, 26, Mix(c, Screen, 0.78f));
        p.Box(x, y - 13, x + 80, y + 13, 1.5f, c);
        T(p, label, x + 40, y, 8, Txt, Align.Center);
        T(p, sub, x, y + 24, 7, TxtD);
    }

    /// <summary>A lead off a bus: a line to an end cap, a knob along it where its value sits, its label above.</summary>
    private static void Lead(Pen p, float bus, float end, float y, Leaf l, double t)
    {
        var c = StateCol(l.State);
        p.Line(bus, y, end, y, 2, LineD);
        float v = float.IsNaN(l.V) ? 0 : MathHelper.Clamp(l.V, 0, 1), kx = bus + 18 + (end - bus - 36) * v;
        p.Line(bus, y, kx, y, 2, l.State == 0 ? Line : Mix(c, Line, 0.3f));
        p.Rect(end - 8, y - 6, 12, 12, l.State == 0 ? LineD : c);
        p.Dot(kx, y, 7, c);
        p.Dot(kx, y, 3, Screen);
        T(p, l.Label, bus + 14, y - 14, 7, Txt);
        T(p, l.Sub, end, y - 14, 7, c, Align.Right);
    }

    // ------------------------------------------------------------------ the red view

    /// <summary>The red view on its own, 600 x 600 into W x H (letterboxed).</summary>
    public static void DrawView(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        const float dw = 600, dh = 600;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        View(pen, d, 10, 10, 590, 590, t);
    }

    /// <summary>The dark red pane: the ship's picture in red with the drives boxed (white lit, red damaged), a caption and a scale line.</summary>
    private static void View(Pen p, Data d, float x0, float y0, float x1, float y1, double t)
    {
        float w = x1 - x0, h = y1 - y0, u = Math.Min(w, h) / 360f;
        p.Rect(x0, y0, w, h, RedBg);
        p.Box(x0, y0, x1, y1, 1.5f, new Color(70, 26, 34));
        T(p, d.DriveCount == 0 ? "NO DRIVES" : "DRIVES " + d.DrivesLit + "/" + d.DriveCount + " LIT", x0 + 16 * u, y0 + 18 * u, 8 * u, Pink);
        p.Line(x0 + 16 * u, y0 + 30 * u, x1 - 16 * u, y0 + 30 * u, Math.Max(1, u), A(Pink, 0.5f));
        T(p, Pct(d.Thr), x1 - 16 * u, y0 + 18 * u, 8 * u, Pink, Align.Right);
        float flare = d.DrivesLit > 0 ? (float)(0.5 + 0.5 * Math.Sin(t * 3)) : 0;
        var placed = Orange.Ship(p, d.Pic, x0 + 20 * u, y0 + 40 * u, x1 - 20 * u, y1 - 34 * u, RedL, A(Pink, 0.18f + 0.25f * flare));
        if (placed.Ok)
            for (int i = 0; i < d.Pic.Boxes.Count && i < d.Marks.Count; i++)
            {
                var bx = d.Pic.Boxes[i]; var b = placed.Box(bx.X, bx.Y, bx.W, bx.H);
                var m = d.Marks[i];
                p.Box(b.X0 - 2, b.Y0 - 2, b.X1 + 2, b.Y1 + 2, Math.Max(1.5f, 1.5f * u), m.Bad ? Red : m.Lit ? Color.White : A(Pink, 0.6f));
            }
        else
        {
            T(p, "NO SHIP PICTURE", (x0 + x1) / 2, (y0 + y1) / 2 - 8 * u, 10 * u, Pink, Align.Center);
            T(p, d.PicWhy, (x0 + x1) / 2, (y0 + y1) / 2 + 12 * u, 6 * u, A(Pink, 0.6f), Align.Center);
        }
        // the scale line down the right, and the two status squares in the corner
        p.Line(x1 - 10 * u, y0 + 44 * u, x1 - 10 * u, y1 - 40 * u, Math.Max(1, u), A(Pink, 0.35f));
        p.Rect(x1 - 52 * u, y1 - 24 * u, 12 * u, 12 * u, d.DrivesLit > 0 ? Cyn : new Color(30, 50, 60));
        p.Rect(x1 - 34 * u, y1 - 24 * u, 12 * u, 12 * u, d.Damaged + d.OffAxis > 0 ? Red : new Color(60, 24, 28));
        T(p, Clip(d.Ship.ToUpperInvariant(), 20), x0 + 16 * u, y1 - 18 * u, 7 * u, A(Pink, 0.8f));
    }
}
