using System;
using System.Collections.Generic;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The fire-control console, in the gold-on-dark look of the Belter weapons panel: a stepped panel with the target
/// scope in its notch; the weapons and fire toggles, the ammunition gauge, the hardpoint list, the railguns' charge as
/// two white bars beside the heat gauge, Damage Control's picture of the ship in gold with the guns marked (flaring
/// while they track or charge), ready lamps per kind, the torpedo button, the target readout and status lamps. The
/// scope is also an app on its own. The reading is in FireControlRead.cs; this file draws only, so the preview can
/// run it.
/// </summary>
internal static partial class FireControl
{
    internal sealed class Gun
    {
        public string Name = "", State = "";
        public int Kind;
        /// <summary>0 dim, 1 fine, 2 busy (loading, charging), 3 bad (hot, off, damaged).</summary>
        public int Tone;
        public bool Ready, Tracking;
    }

    internal sealed class Data
    {
        public double ReadAt = -100, SlowAt = -100;
        public string Ship = "";
        public readonly List<Gun> Guns = new List<Gun>();
        public int Sel;
        public int[] Count = new int[4], ReadyCount = new int[4];
        public int Ready, Tracking, Mags, Loading, Hot, On;
        public bool Charging;
        public float AmmoFrac = float.NaN, Heat = float.NaN;
        /// <summary>The two white bars: the railguns' charge (or another gun's magazine), with a short code.</summary>
        public readonly List<(string Code, float V, bool Hot)> Bars = new List<(string, float, bool)>();
        public string Target;
        public double TargetDist = -1;
        /// <summary>Where the target is from the cockpit: X right, Y down, 1 = 90 degrees off the nose; Az and El in degrees.</summary>
        public bool Bearing;
        public float Bx, By, Az, El;
        public ShipPic Pic;
        public string PicWhy = "";
        /// <summary>For each of the picture's Boxes (the guns, in order): is that gun ready.</summary>
        public readonly List<bool> MarkReady = new List<bool>();
    }

    private static readonly Color Bg = new Color(8, 9, 12), Panel = new Color(24, 22, 20), Hatch = new Color(36, 33, 29),
        Gold = new Color(232, 200, 72), GoldM = new Color(170, 145, 55), GoldD = new Color(95, 80, 36),
        Cy = new Color(95, 205, 240), CyD = new Color(30, 72, 92), Wh = new Color(236, 236, 226), Seg = new Color(195, 205, 215), SegD = new Color(50, 56, 64),
        Blu = new Color(70, 160, 225), BluD = new Color(24, 52, 80), Lime = new Color(195, 240, 85), Red = new Color(240, 70, 60), Ink = new Color(14, 16, 18),
        Navy = new Color(16, 16, 72), Lav = new Color(200, 210, 255), LavD = new Color(80, 86, 165);

    private static void T(Pen p, string s, float x, float y, float sz, Color c, Align a = Align.Left, bool mono = true)
    {
        if (!string.IsNullOrEmpty(s)) p.Text(s, x, y - sz * 0.6f, sz * 1.2f, c, a, mono);
    }

    private static string Clip(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : s.Substring(0, n - 1) + ".";
    private static string Pct(float v) => float.IsNaN(v) ? "--" : ((int)Math.Round(v * 100)).ToString(C) + "%";
    private static string Dist(double m) => m < 0 ? "--" : m >= 10000 ? (m / 1000).ToString("0", C) + " KM" : m >= 1000 ? (m / 1000).ToString("0.0", C) + " KM" : m.ToString("0", C) + " M";

    /// <summary>A label in a gold pill.</summary>
    private static void Pill(Pen p, float x0, float y0, float x1, float y1, string s, Color edge, Color text, Color? fill = null, float sz = 8)
    {
        if (fill.HasValue) p.Rect(x0, y0, x1 - x0, y1 - y0, fill.Value);
        p.Box(x0, y0, x1, y1, 1.2f, edge);
        T(p, s, (x0 + x1) / 2, (y0 + y1) / 2, sz, text, Align.Center);
    }

    /// <summary>Segments up a column, lit from the bottom.</summary>
    private static void Segs(Pen p, float x0, float y0, float x1, float y1, int n, float f, Color on, Color off)
    {
        int lit = float.IsNaN(f) ? 0 : (int)Math.Round(MathHelper.Clamp(f, 0, 1) * n);
        float h = (y1 - y0) / n;
        for (int i = 0; i < n; i++) p.Rect(x0, y1 - (i + 1) * h + 1.5f, x1 - x0, h - 3, i < lit ? on : off);
    }

    // ------------------------------------------------------------------ the console

    /// <summary>The 1400 x 760 design into W x H (letterboxed).</summary>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        const float dw = 1400, dh = 760;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        Body(pen);
        Scope(pen, d, 950, 22, 1374, 140, t);

        bool lockOn = d.Target != null;
        T(pen, "FIRE CONTROL", 470, 54, 26, Gold, Align.Center, false);
        T(pen, Clip(d.Ship.ToUpperInvariant(), 30), 470, 80, 8, GoldM, Align.Center);

        // ---- the toggles down the left, and the lock bar
        Toggle(pen, 44, 66, "SYS", d.On > 0);
        Toggle(pen, 44, 148, "FIRE", d.Tracking > 0);
        p.Rect(pen.X + 44 * k, pen.Y + 318 * k, 60 * k, 8 * k, lockOn ? Cy : CyD);
        for (int i = 0; i < 4; i++) pen.Line(46 + i * 18, 332, 46 + i * 18, 338, 1.2f, GoldM);

        // ---- the ammunition gauge
        pen.Box(120, 90, 210, 330, 1.5f, GoldM);
        pen.Rect(120, 90, 30, 4, GoldM);
        Segs(pen, 132, 104, 198, 318, 18, d.AmmoFrac, Seg, SegD);
        Pill(pen, 120, 340, 210, 362, "AMMO " + Pct(d.AmmoFrac), GoldM, Gold);

        // ---- the hardpoint list with its scroll bar
        pen.Box(224, 86, 420, 330, 1.5f, GoldM);
        int first = d.Guns.Count > 8 ? Math.Max(0, Math.Min(d.Sel - 3, d.Guns.Count - 8)) : 0;
        // it follows the gun in use until it's scrolled
        first = ScreenUi.Scroll(pen, "guns", 224, 86, 420, 330, d.Guns.Count, 8, 1, first);
        for (int i = 0; i < 8; i++)
        {
            float y = 96 + i * 29;
            int gi = first + i;
            // no empty rows past the ship's guns (one, when it has none)
            if (gi >= d.Guns.Count) { if (gi == 0) pen.Box(234, y, 392, y + 22, 1, CyD); continue; }
            var g = d.Guns[gi];
            Color tc = g.Tone == 3 ? Red : g.Tone == 2 ? Gold : g.Tone == 1 ? Cy : Mix(Cy, Bg, 0.5f);
            if (gi == d.Sel)
            {
                pen.Rect(234, y, 158, 22, Mix(Cy, Wh, 0.35f));
                tc = Ink;
            }
            else pen.Box(234, y, 392, y + 22, 1.2f, Mix(Cy, Bg, 0.25f));
            T(pen, Clip(g.Name, 11), 242, y + 11, 8, tc);
            T(pen, g.State, 386, y + 11, 8, tc, Align.Right);
        }
        pen.Box(400, 92, 409, 324, 1, GoldD);
        float th = d.Guns.Count > 8 ? 230f * 8 / d.Guns.Count : 230f, ty = d.Guns.Count > 8 ? 93 + (230 - th) * first / (d.Guns.Count - 8) : 93;
        pen.Rect(401, ty, 7, th, GoldM);
        Pill(pen, 224, 340, 420, 362, d.Guns.Count == 0 ? "NO WEAPONS" : "HARDPOINTS " + d.Guns.Count.ToString(C), GoldM, Gold);

        // ---- the charge bars and the heat gauge
        pen.Box(444, 86, 720, 330, 1.5f, GoldM);
        for (int i = 0; i < 2; i++)
        {
            float x = 466 + i * 58;
            pen.Rect(x, 100, 28, 200, new Color(38, 38, 36));
            if (i < d.Bars.Count)
            {
                var b = d.Bars[i];
                float v = float.IsNaN(b.V) ? 0 : MathHelper.Clamp(b.V, 0, 1);
                pen.Rect(x, 100 + 200 * (1 - v), 28, 200 * v, b.Hot ? Red : Wh);
                for (int j = 0; j < 3; j++) pen.Dot(x + 40, 290 - j * 85, 4, v >= (j + 1) / 3f - 0.01f ? Cy : CyD);
                T(pen, b.Code, x + 14, 314, 8, GoldM, Align.Center);
            }
            else T(pen, "--", x + 14, 314, 8, GoldD, Align.Center);
        }
        bool hot = !float.IsNaN(d.Heat) && d.Heat > 0.8f;
        pen.Box(600, 96, 700, 322, 1, GoldD);
        Segs(pen, 610, 102, 690, 316, 16, d.Heat, hot ? Red : Blu, BluD);
        Pill(pen, 444, 340, 596, 362, d.Charging ? "CHARGING" : "CHARGE", GoldM, d.Charging ? Lime : Gold);
        Pill(pen, 604, 340, 720, 362, "HEAT " + Pct(d.Heat), GoldM, hot ? Red : Gold);
        T(pen, "LIVE", 582, 378, 8, GoldM, Align.Center);

        // ---- the scan strip: the ship in gold, the guns marked; it flares while the guns track or charge
        float flare = d.Tracking > 0 || d.Charging ? (float)(0.5 + 0.5 * Math.Sin(t * 4)) : 0;
        pen.Rect(176, 392, 708, 266, new Color(10, 12, 10));
        pen.Box(176, 392, 884, 658, 1.5f, Gold);
        T(pen, "SCAN", 872, 404, 8, GoldM, Align.Right);
        var placed = Orange.Ship(pen, d.Pic, 190, 404, 870, 648, Mix(Gold, Lime, 0.25f + 0.5f * flare), A(Lime, 0.15f + 0.45f * flare));
        if (placed.Ok)
            for (int i = 0; i < d.Pic.Boxes.Count && i < d.MarkReady.Count; i++)
            {
                var bx = d.Pic.Boxes[i]; var b = placed.Box(bx.X, bx.Y, bx.W, bx.H);
                float mx = (b.X0 + b.X1) / 2, my = (b.Y0 + b.Y1) / 2;
                pen.Box(mx - 6, my - 6, mx + 6, my + 6, 1.5f, d.MarkReady[i] ? Cy : Red);
            }
        else
        {
            T(pen, "NO SHIP PICTURE", 530, 512, 12, GoldM, Align.Center);
            T(pen, d.PicWhy, 530, 536, 8, GoldD, Align.Center);
        }
        Color ic = placed.Ok ? Gold : GoldD;
        pen.Box(146, 480, 164, 498, 1.5f, ic); pen.Dot(155, 522, 4, ic); pen.Box(146, 540, 164, 558, 1.5f, ic);
        pen.Dot(898, 600, 4, Cy); pen.Dot(898, 620, 4, d.Ready > 0 ? Cy : CyD);

        // ---- right: ready lamps per kind, the torpedo button, the kind tabs
        Lamps(pen, 960, 190, "PDC", d.Count[0], d.ReadyCount[0]);
        Lamps(pen, 960, 236, "RAIL", d.Count[1], d.ReadyCount[1]);
        bool torp = d.Count[2] > 0, torpReady = d.ReadyCount[2] > 0;
        pen.Rect(1080, 178, 170, 72, torp ? new Color(22, 64, 104) : new Color(18, 30, 44));
        pen.Box(1080, 178, 1250, 250, 2, torp ? Cy : CyD);
        T(pen, torp ? "TORP " + d.ReadyCount[2] + "/" + d.Count[2] : "NO TORPEDOES", 1150, 214, torp ? 13 : 9, torp ? Wh : Mix(Cy, Bg, 0.4f), Align.Center);
        pen.Dot(1234, 214, 6, torpReady ? Wh : CyD);
        string[] kinds = { "PDC", "RAIL", "TORP", "GUN" };
        for (int i = 0; i < 4; i++)
            Pill(pen, 950 + i * 76, 268, 1018 + i * 76, 290, kinds[i], GoldD, d.ReadyCount[i] > 0 ? Gold : d.Count[i] > 0 ? GoldM : GoldD,
                d.Count[i] > 0 ? A(GoldD, 0.45f) : (Color?)null);

        // ---- the target readout
        pen.Box(950, 306, 1300, 600, 1.5f, Gold);
        pen.Box(962, 318, 1288, 588, 1, GoldM);
        pen.Line(1125, 300, 1125, 318, 1.5f, Gold); pen.Line(1125, 588, 1125, 612, 1.5f, Gold);
        T(pen, "TARGET", 1125, 334, 8, GoldM, Align.Center);
        T(pen, lockOn ? Clip(d.Target, 16) : "NO LOCK", 1125, 440, lockOn ? 22 : 18, lockOn ? Wh : GoldD, Align.Center, false);
        T(pen, lockOn ? Dist(d.TargetDist) : "", 976, 566, 10, Cy);
        T(pen, d.Bearing ? d.Az.ToString("0", C) + "/" + d.El.ToString("0", C) : "", 1125, 566, 8, Seg, Align.Center);
        T(pen, d.Tracking > 0 ? "TRACK " + d.Tracking : "--", 1276, 566, 8, Seg, Align.Right);

        // ---- the status lamps down the right edge
        var lamps = new (string L, bool On, Color C)[]
        {
            ("ON", d.On > 0, Gold), ("RDY", d.Ready > 0, Gold), ("TRK", d.Tracking > 0, Blu), ("LD", d.Loading > 0, Gold), ("HOT", d.Hot > 0, Red),
        };
        for (int i = 0; i < lamps.Length; i++)
        {
            float y = 180 + i * 86;
            Pill(pen, 1316, y, 1352, y + 36, lamps[i].L, lamps[i].On ? lamps[i].C : GoldD, lamps[i].On ? Ink : GoldD, lamps[i].On ? lamps[i].C : (Color?)null, 7);
        }

        // ---- the tabs along the bottom, and the arrow
        var tabs = new[]
        {
            "GUNS " + d.Guns.Count, "READY " + d.Ready, "TRACK " + d.Tracking, "MAGS " + d.Mags, "HOT " + d.Hot,
        };
        for (int i = 0; i < tabs.Length; i++) ScreenUi.Opens(pen, 216 + i * 146, 686, 132, 26, Cat.Weapons);
        for (int i = 0; i < 4; i++) if (d.Count[i] > 0) ScreenUi.Opens(pen, 950 + i * 76, 268, 68, 22, Cat.Weapons);
        if (torp) ScreenUi.Opens(pen, 1080, 178, 170, 72, Cat.Weapons);
        for (int i = 0; i < tabs.Length; i++)
            Pill(pen, 216 + i * 146, 686, 348 + i * 146, 712, tabs[i], GoldM, i == 4 && d.Hot > 0 ? Red : Gold);
        pen.Box(1312, 686, 1356, 712, 1.5f, Cy);
        pen.Line(1320, 699, 1342, 699, 2, Cy);
        Tri(pen, 1344, 699, 10, 10, MathHelper.PiOver2, Cy);
    }

    private static void Tri(Pen p, float x, float y, float w, float h, float rot, Color c) => p.P.Tri(p.X + x * p.K, p.Y + y * p.K, w * p.K, h * p.K, rot, c);

    /// <summary>The panel: a stepped outline (the scope sits in the notch), filled, with a faint hatch.</summary>
    private static void Body(Pen p)
    {
        p.Rect(20, 20, 860, 720, Panel);
        p.Rect(880, 150, 500, 590, Panel);
        for (int i = 0; i < 13; i++) p.Rect(880, 20 + i * 10, 50f * (i + 1) / 13, 10, Panel);
        for (float y = 30; y < 740; y += 20) p.Rect(22, y, (y < 150 ? 858 + 50 * (y - 20) / 130 : 1356) - 2, 1, Hatch);
        for (float x = 30; x < 1380; x += 20) { float top = x < 880 ? 20 : x < 930 ? 20 + 130 * (x - 880) / 50 : 150; p.Rect(x, top + 2, 1, 738 - top, Hatch); }
        p.Line(20, 20, 880, 20, 2, Gold); p.Line(880, 20, 930, 150, 2, Gold); p.Line(930, 150, 1380, 150, 2, Gold);
        p.Line(1380, 150, 1380, 740, 2, Gold); p.Line(1380, 740, 20, 740, 2, Gold); p.Line(20, 740, 20, 20, 2, Gold);
    }

    private static void Toggle(Pen p, float x, float y, string label, bool on)
    {
        T(p, label, x - 2, y, 9, GoldM);
        p.Box(x, y + 12, x + 40, y + 52, 2, on ? Cy : CyD);
        if (on) p.Rect(x + 9, y + 21, 22, 22, Cy);
        else p.Box(x + 9, y + 21, x + 31, y + 43, 1.2f, CyD);
    }

    private static void Lamps(Pen p, float x, float y, string label, int count, int ready)
    {
        for (int i = 0; i < 4; i++)
        {
            float cx = x + i * 26;
            if (i < ready) p.Dot(cx, y, 7, Cy);
            else if (i < count) { p.Dot(cx, y, 7, CyD); p.Dot(cx, y, 4, Panel); }
            else p.Dot(cx, y, 3, SegD);
        }
        T(p, count == 0 ? "NO " + label : label + " " + ready + "/" + count, x - 6, y + 20, 8, count == 0 ? Mix(Cy, Bg, 0.5f) : Cy);
    }

    // ------------------------------------------------------------------ the target scope

    /// <summary>The scope on its own, 800 x 500 into W x H (letterboxed).</summary>
    public static void DrawScope(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        const float dw = 800, dh = 500;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        Scope(pen, d, 16, 16, 784, 484, t);
    }

    /// <summary>
    /// A navy pane: two rings, a broad band across them (it turns slowly while nothing is locked, and points at the
    /// target when something is), the target as a bright dot where it lies from the nose, and its name, range and bearing.
    /// </summary>
    private static void Scope(Pen p, Data d, float x0, float y0, float x1, float y1, double t)
    {
        float w = x1 - x0, h = y1 - y0;
        p.Rect(x0, y0, w, h, Navy);
        p.Box(x0, y0, x1, y1, 1.5f, LavD);
        float cx = x0 + w * 0.54f, cy = y0 + h / 2, r1 = h * 0.40f, r2 = h * 0.25f, lw = Math.Max(1.5f, h * 0.03f);
        bool lockOn = d.Target != null;
        // the band: two broad translucent strokes through the middle
        double ang = d.Bearing && (d.Bx != 0 || d.By != 0) ? Math.Atan2(d.By, d.Bx) : MathHelper.ToRadians(-55f) + (lockOn ? 0 : t * 0.35);
        float co = (float)Math.Cos(ang), si = (float)Math.Sin(ang);
        foreach (float off in new[] { -0.28f, 0.28f })
        {
            float ox = -si * off * r1, oy = co * off * r1, L = r1 * 1.12f;
            p.Line(cx + ox - co * L, cy + oy - si * L, cx + ox + co * L, cy + oy + si * L, h * 0.11f, A(Lav, 0.28f));
        }
        p.Arc(cx, cy, r1, 0, 360, lw, Lav, 6);
        p.Arc(cx, cy, r2, 0, 360, lw * 0.9f, Lav, 8);
        p.Arc(cx, cy, r1 * 1.22f, 160, 235, lw * 0.8f, A(Lav, 0.85f), 6);
        p.Rect(x0 + w * 0.05f, y0 + h * 0.1f, w * 0.08f, h * 0.07f, Lav);
        // the target
        if (d.Bearing)
        {
            float f = (float)Math.Sqrt(d.Bx * d.Bx + d.By * d.By), s = f > 1 ? 1 / f : 1;
            float tx = cx + d.Bx * s * r1, ty = cy + d.By * s * r1;
            p.Dot(tx, ty, h * 0.075f, A(Lav, 0.25f));
            p.Dot(tx, ty, h * 0.045f, f > 1 ? Lav : Color.White);
            if (f > 1) p.Dot(tx, ty, h * 0.025f, Navy);
        }
        float tz = Math.Max(5, Math.Min(h * 0.065f, w * 0.024f));
        T(p, lockOn ? Clip(d.Target, 14) : "NO LOCK", x0 + w * 0.05f, y1 - h * 0.27f, tz, Lav);
        T(p, lockOn ? Dist(d.TargetDist) : "SCANNING", x0 + w * 0.05f, y1 - h * 0.17f, tz, Lav);
        T(p, d.Bearing ? "BRG " + d.Az.ToString("0", C) + " " + d.El.ToString("0", C) : "", x0 + w * 0.05f, y1 - h * 0.07f, tz, Lav);
        for (int i = 0; i < 5; i++) p.Dot(x1 - w * 0.04f, y0 + h * (0.3f + i * 0.1f), h * 0.02f, lockOn && i < 1 + d.Tracking ? Lav : LavD);
    }
}
