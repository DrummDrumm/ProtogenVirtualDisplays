using System;
using System.Collections.Generic;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The green avionics set: four cockpit panels in thin green lines on black. Flight (speed and gravity gauges round an
/// attitude ball, a heading strip, water and battery tubes, a compass with the contacts, power and load scales);
/// drives and power (a column per drive with water and battery, a thrust ruler, the power table and a five-minute
/// power trace); sensors (a tilted radar plane with the contacts on stalks, an alert box for a hostile one, the
/// antennas, and a contact list); systems (the power tree from the sources to the bus to its users, ship info, alerts,
/// two dials, level bars and the event log). Each is a 600 x 840 design; the strip puts all four side by side. The
/// reading is in AvionicsRead.cs; this file draws only, so the preview can run it.
/// </summary>
internal static partial class Avionics
{
    internal sealed class Contact
    {
        public string Name = "", Kind = "";
        public double Dist, Closing;
        /// <summary>0 friendly, 1 neutral, 2 hostile.</summary>
        public int Rel;
        /// <summary>Where it lies from the seat, in radar ranges: right, forward, up.</summary>
        public float X, Y, U;
        /// <summary>Bearing from the nose, degrees clockwise.</summary>
        public float Brg;
    }

    internal sealed class Alert { public string Text = ""; public int Level; public bool Box; }

    internal sealed class Data
    {
        public double ReadAt = -100, HistAt = -100;
        public string Ship = "";
        public DriveStatus.Data D = new DriveStatus.Data();
        public PowerGrid.Data P = new PowerGrid.Data();
        // flight
        public double Speed, VSpeed = double.NaN, Alt = double.NaN, Sea = double.NaN, Mass;
        public float Grav, Heading, Pitch, Roll;
        public bool InGrav, Damp, Docked, Parked, Seat;
        // sensors
        public readonly List<Contact> Contacts = new List<Contact>();
        public double Range = 50000, Ant, Bcn;
        public string Laser = "--", Track = "";
        public double TrackDist;
        public int Antennas, AntennasOn, Hostile;
        public readonly List<bool> AntOn = new List<bool>();
        // systems
        public string Core = "--", Class = "--";
        public int Blocks, Damaged;
        /// <summary>The services' second gas (H2O, or H2 on a ship with hydrogen tanks and no water).</summary>
        public string Gas2 = "H2O";
        public float Air = float.NaN, O2 = float.NaN, Water = float.NaN, Ice = float.NaN, Fuel = float.NaN, Cargo = float.NaN, Ammo = float.NaN;
        public int Leaks;
        public readonly List<Alert> Alerts = new List<Alert>();
        public readonly List<(string Text, int Col)> Log = new List<(string, int)>();
        public readonly Orange.History Pwr = new Orange.History(60);
        public int Samples;
    }

    private static readonly Color Bg = new Color(5, 7, 7), G = new Color(95, 210, 115), GM = new Color(60, 140, 78), GD = new Color(24, 52, 32), GDD = new Color(12, 26, 16),
        Cy = new Color(120, 200, 222), CyD = new Color(40, 80, 92), Red = new Color(222, 72, 62), RedD = new Color(90, 30, 26), Txt = new Color(176, 214, 184), TxtD = new Color(84, 116, 94),
        Sky = new Color(150, 200, 226), Ground = new Color(196, 124, 82), Wing = new Color(230, 190, 70), Wh = new Color(225, 235, 228);

    public const int Flight = 0, Drives = 1, Sensors = 2, Systems = 3, Strip = 4;

    private static void T(Pen p, string s, float x, float y, float sz, Color c, Align a = Align.Left, bool mono = true)
    {
        if (!string.IsNullOrEmpty(s)) p.Text(s, x, y - sz * 0.6f, sz * 1.2f, c, a, mono);
    }

    private static string Clip(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : s.Substring(0, n - 1) + ".";
    private static string Pct(float v) => float.IsNaN(v) ? "--" : ((int)Math.Round(v * 100)).ToString(C) + "%";
    private static float V01(float v) => float.IsNaN(v) ? 0 : MathHelper.Clamp(v, 0, 1);
    public static string Dist(double m) => double.IsNaN(m) ? "--" : m >= 10000 ? (m / 1000).ToString("0", C) + " km" : m >= 1000 ? (m / 1000).ToString("0.0", C) + " km" : m.ToString("0", C) + " m";
    private static string Spd(double v) => Math.Abs(v) >= 1000 ? (v / 1000).ToString("0.00", C) + " km/s" : v.ToString("0", C) + " m/s";
    private static string MW(double v) => v >= 1 ? v.ToString("0.0", C) + " MW" : (v * 1000).ToString("0", C) + " kW";
    private static Color Rel(int r) => r == 2 ? Red : r == 0 ? G : Wh;

    /// <summary>One panel (Flight, Drives, Sensors, Systems) or the Strip of all four into W x H, letterboxed.</summary>
    public static void Draw(IPaint p, Data d, int which, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        float dw = which == Strip ? 2440 : 600, dh = 840;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        if (which != Strip) { Panel(pen, d, which, t); return; }
        for (int i = 0; i < 4; i++)
        {
            var q = pen; q.X = pen.X + i * 610 * k;
            Panel(q, d, i, t);
        }
    }

    private static void Panel(Pen p, Data d, int which, double t)
    {
        // corner brackets and the frame line
        p.Box(8, 8, 592, 832, 1, GDD);
        foreach (var (cx, cy, sx, sy) in new[] { (8f, 8f, 1, 1), (592f, 8f, -1, 1), (8f, 832f, 1, -1), (592f, 832f, -1, -1) })
        {
            p.Line(cx, cy, cx + 28 * sx, cy, 2, GM);
            p.Line(cx, cy, cx, cy + 28 * sy, 2, GM);
        }
        p.Line(30, 800, 570, 800, 1, GD);
        switch (which)
        {
            case Flight: FlightPanel(p, d, t); break;
            case Drives: DrivesPanel(p, d, t); break;
            case Sensors: SensorsPanel(p, d, t); break;
            default: SystemsPanel(p, d, t); break;
        }
    }

    private static void Footer(Pen p, params string[] parts) => T(p, string.Join("   //   ", parts), 34, 816, 7, TxtD);

    /// <summary>The row of toggles along the top: 0 off, 1 green, 2 red.</summary>
    private static void Toggles(Pen p, string[] l, int[] s, params Cat?[] lists)
    {
        float w = (540 - (l.Length - 1) * 8) / l.Length;
        for (int i = 0; i < l.Length; i++)
        {
            float x = 30 + i * (w + 8);
            var c = s[i] == 1 ? G : s[i] == 2 ? Red : GD;
            if (s[i] != 0) p.Rect(x, 34, w, 20, A(c, 0.85f));
            p.Box(x, 34, x + w, 54, 1, s[i] == 0 ? GD : c);
            // the dampeners and parking switch as the game's own keys do; the rest open their blocks
            if (l[i] != "DAMP" && l[i] != "PARK") ScreenUi.Opens(p, x, 34, w, 20, lists[i]);
            else if (ScreenUi.Now?.Open != null)
                (p.P as Cockpit.IZones)?.Zone(p.X + x * p.K, p.Y + 34 * p.K, w * p.K, 20 * p.K, (int)(l[i] == "DAMP" ? Cockpit.Fn.Damp : Cockpit.Fn.Gear));
            T(p, l[i], x + w / 2, 44, 7, s[i] == 0 ? TxtD : Bg, Align.Center);
        }
    }

    private static void Tri(Pen p, float x, float y, float w, float h, float rot, Color c) => p.P.Tri(p.X + x * p.K, p.Y + y * p.K, w * p.K, h * p.K, rot, c);

    private static void EllipseLine(Pen p, float cx, float cy, float rx, float ry, float w, Color c, int n = 48)
    {
        for (int i = 0; i < n; i++)
        {
            double a = i * Math.PI * 2 / n, b = (i + 1) * Math.PI * 2 / n;
            p.Line(cx + rx * (float)Math.Cos(a), cy + ry * (float)Math.Sin(a), cx + rx * (float)Math.Cos(b), cy + ry * (float)Math.Sin(b), w, c);
        }
    }

    // ------------------------------------------------------------------ flight

    private static void FlightPanel(Pen p, Data d, double t)
    {
        var D = d.D;
        bool parkd = d.Parked, alert = d.Hostile > 0 || d.Leaks > 0 || D.DrivesDamaged > 0;
        Toggles(p, new[] { "DAMP", "GRAV", "BURN", "DOCK", "PARK", "ALERT" },
            new[] { d.Damp ? 1 : 2, d.InGrav ? 1 : 0, D.DrivesLit > 0 ? 2 : 0, d.Docked ? 1 : 0, parkd ? 1 : 0, alert ? 2 : 0 },
            null, null, Cat.Drives, Cat.Dock, null, Cat.Damaged);

        // the speed gauge: its scale grows with the speed
        double top = 500;
        foreach (var s in new double[] { 100, 250, 500, 1000, 2500, 5000, 10000, 25000, 50000 }) { top = s; if (d.Speed * 1.1 <= s) break; }
        Gauge(p, 104, 236, 84, (float)(d.Speed / top), 0.85f, "SPEED", Spd(d.Speed), top >= 1000 ? (top / 1000).ToString("0.#", C) + "k" : top.ToString("0", C));
        Gauge(p, 496, 236, 84, d.Grav / 2f, 0.6f, "GRAVITY", d.Grav.ToString("0.00", C) + " g", "2.0");
        Ball(p, d, 300, 206, 112);

        // altitude, vertical speed, sea level
        bool fall = !double.IsNaN(d.VSpeed) && d.VSpeed < -5;
        T(p, "ALT", 34, 346, 7, Txt); T(p, double.IsNaN(d.Alt) ? "SPACE" : Dist(d.Alt), 80, 346, 7, Txt);
        T(p, "V/S", 34, 366, 7, fall ? Red : Txt); T(p, double.IsNaN(d.VSpeed) ? "--" : d.VSpeed.ToString("0", C) + " m/s", 80, 366, 7, fall ? Red : Txt);
        T(p, "SEA", 34, 386, 7, Txt); T(p, double.IsNaN(d.Sea) ? "--" : Dist(d.Sea), 80, 386, 7, Txt);
        bool low = !double.IsNaN(d.Alt) && d.Alt < 200;
        p.Box(420, 340, 486, 358, 1, low ? Red : GD); if (low) p.Rect(420, 340, 66, 18, A(Red, 0.7f));
        T(p, "ALT LO", 453, 349, 6, low ? Bg : TxtD, Align.Center);
        p.Box(494, 340, 566, 358, 1, fall ? Red : GD); if (fall) p.Rect(494, 340, 72, 18, A(Red, 0.7f));
        T(p, "V/S", 530, 349, 6, fall ? Bg : TxtD, Align.Center);

        // the heading strip
        float hx0 = 210, hx1 = 430, hy = 382;
        p.Box(hx0, hy - 14, hx1, hy + 12, 1, GD);
        for (int deg = -40; deg <= 40; deg++)
        {
            int h = (int)Math.Floor(d.Heading) + deg;
            float x = (hx0 + hx1) / 2 + (h - d.Heading) * 2.6f;
            if (x < hx0 + 2 || x > hx1 - 2 || ((h % 360) + 360) % 5 != 0) continue;
            int hh = ((h % 360) + 360) % 360;
            p.Line(x, hy + 10, x, hy + (hh % 10 == 0 ? 0 : 5), 1, GM);
            if (hh % 30 == 0) T(p, hh.ToString("000", C), x, hy - 6, 5.5f, TxtD, Align.Center);
        }
        Tri(p, (hx0 + hx1) / 2, hy + 20, 10, 9, 0, Wh);
        T(p, "HDG " + ((int)d.Heading).ToString("000", C), (hx0 + hx1) / 2, hy + 36, 7, G, Align.Center);

        // water and battery tubes
        Tube(p, 54, 470, 740, D.Water, G, D.Prop);
        Tube(p, 100, 470, 740, d.P.Charge, Cy, "BAT");
        Compass(p, d, 310, 606, 148);
        Scale(p, 524, 470, 740, d.P.ReacLoad, "PWR");
        Scale(p, 566, 470, 740, d.P.Load, "LOAD");

        Footer(p, "FLIGHT", d.Damp ? "DAMPENERS ON" : "DAMPENERS OFF", "GRID " + (d.Mass >= 1000 ? (d.Mass / 1000).ToString("#,0", C) + " t" : d.Mass.ToString("0", C) + " kg"));
    }

    /// <summary>A round gauge: 270 degrees from bottom left, red from redFrom, a needle at v (0-1).</summary>
    private static void Gauge(Pen p, float cx, float cy, float r, float v, float redFrom, string label, string val, string max)
    {
        p.Arc(cx, cy, r, 135, 405, 1.5f, GM, 6);
        p.Arc(cx, cy, r - 5, 135 + 270 * redFrom, 405, 6, Red, 5);
        for (int i = 0; i <= 20; i++)
        {
            double a = MathHelper.ToRadians(135 + i * 13.5);
            float l = i % 5 == 0 ? 12 : 6;
            p.Line(cx + (r - 2) * (float)Math.Cos(a), cy + (r - 2) * (float)Math.Sin(a), cx + (r - 2 - l) * (float)Math.Cos(a), cy + (r - 2 - l) * (float)Math.Sin(a), 1, GM);
        }
        T(p, "0", cx - r * 0.5f, cy + r * 0.62f, 6, TxtD, Align.Center);
        T(p, max, cx + r * 0.5f, cy + r * 0.62f, 6, TxtD, Align.Center);
        T(p, label, cx, cy - r * 0.42f, 7, TxtD, Align.Center);
        double na = MathHelper.ToRadians(135 + 270 * MathHelper.Clamp(v, 0, 1.03f));
        p.Line(cx, cy, cx + (r - 14) * (float)Math.Cos(na), cy + (r - 14) * (float)Math.Sin(na), 3, Wh);
        p.Dot(cx, cy, 6, Wh);
        T(p, val, cx, cy + r * 0.36f, 8, G, Align.Center);
    }

    /// <summary>The attitude ball: sky over ground, the horizon turned by the roll and moved by the pitch, a pitch ladder, the ship's wings fixed.</summary>
    private static void Ball(Pen p, Data d, float cx, float cy, float R)
    {
        p.Dot(cx, cy, R, Sky);
        float a = -d.Roll * MathHelper.Pi / 180, nx = (float)Math.Sin(a), ny = (float)Math.Cos(a), s = R / 60f;
        float off = MathHelper.Clamp(d.Pitch, -89, 89) * s;
        // the ground, in horizontal strips each clipped to the half below the horizon
        int strips = 44;
        float sh = 2 * R / strips;
        for (int i = 0; i < strips; i++)
        {
            float dy = -R + (i + 0.5f) * sh, hw = (float)Math.Sqrt(Math.Max(0, R * R - dy * dy));
            float lo = -hw, hi = hw;
            if (Math.Abs(nx) < 1e-4f) { if (dy * ny < off) continue; }
            else
            {
                float edge = (off - dy * ny) / nx;
                if (nx > 0) lo = Math.Max(lo, edge); else hi = Math.Min(hi, edge);
            }
            if (hi > lo) p.Rect(cx + lo, cy + dy - sh / 2, hi - lo, sh + 0.6f, Ground);
        }
        // the horizon and the pitch ladder
        float tx = (float)Math.Cos(a), ty = -(float)Math.Sin(a);
        void Rung(float deg, float half, Color c)
        {
            float px = cx + nx * (off - deg * s), py = cy + ny * (off - deg * s);
            float rr = (float)Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
            if (rr + half * 0.4f > R - 6) return;
            p.Line(px - tx * half, py - ty * half, px + tx * half, py + ty * half, 1.5f, c);
            if (deg != 0) T(p, Math.Abs(deg).ToString("0", C), px + tx * (half + 12), py + ty * (half + 12), 5.5f, A(Bg, 0.7f), Align.Center);
        }
        Rung(0, R, Wh);
        foreach (var m in new float[] { -40, -30, -20, -10, 10, 20, 30, 40 }) Rung(m, m % 20 == 0 ? 34 : 20, m > 0 ? A(Bg, 0.6f) : A(Wh, 0.75f));
        p.Arc(cx, cy, R, 0, 360, 3, GM, 6);
        // the roll scale and pointer
        for (int i = -3; i <= 3; i++)
        {
            double ra = MathHelper.ToRadians(-90 + i * 15);
            p.Line(cx + (R + 2) * (float)Math.Cos(ra), cy + (R + 2) * (float)Math.Sin(ra), cx + (R + 10) * (float)Math.Cos(ra), cy + (R + 10) * (float)Math.Sin(ra), 1.5f, GM);
        }
        double pa = MathHelper.ToRadians(-90 - d.Roll);
        Tri(p, cx + (R - 10) * (float)Math.Cos(pa), cy + (R - 10) * (float)Math.Sin(pa), 12, 10, (float)(pa + Math.PI / 2), Wh);
        // the wings
        p.Line(cx - 66, cy, cx - 22, cy, 4, Wing); p.Line(cx - 22, cy, cx - 10, cy + 9, 4, Wing);
        p.Line(cx + 66, cy, cx + 22, cy, 4, Wing); p.Line(cx + 22, cy, cx + 10, cy + 9, 4, Wing);
        p.Dot(cx, cy, 4, Wing);
        if (!d.InGrav) T(p, "ECLIPTIC", cx, cy + R - 18, 5.5f, A(Bg, 0.75f), Align.Center);
    }

    private static void Tube(Pen p, float x, float y0, float y1, float v, Color c, string label)
    {
        float w = 30, f = V01(v);
        p.Dot(x, y0 + w / 2, w / 2, GM); p.Dot(x, y1 - w / 2, w / 2, GM); p.Rect(x - w / 2, y0 + w / 2, w, y1 - y0 - w, GM);
        p.Dot(x, y0 + w / 2, w / 2 - 2, Bg); p.Dot(x, y1 - w / 2, w / 2 - 2, Bg); p.Rect(x - w / 2 + 2, y0 + w / 2, w - 4, y1 - y0 - w, Bg);
        float iw = w - 10, top = y1 - 5 - (y1 - y0 - 10) * f;
        if (f > 0.01f)
        {
            p.Rect(x - iw / 2, top + iw / 2, iw, Math.Max(0, y1 - 5 - iw / 2 - top - iw / 2), A(c, 0.75f));
            p.Dot(x, y1 - 5 - iw / 2, iw / 2, A(c, 0.75f));
            p.Rect(x - iw / 2, top, iw, 3, Wh);
        }
        T(p, label, x, y1 + 14, 6.5f, TxtD, Align.Center);
        T(p, Pct(v), x, y1 + 30, 7, f < 0.15f && !float.IsNaN(v) ? Red : c, Align.Center);
    }

    private static void Scale(Pen p, float x, float y0, float y1, float v, string label)
    {
        float f = V01(v);
        p.Line(x, y0, x, y1, 1, GM);
        for (int i = 0; i <= 20; i++) p.Line(x, y0 + (y1 - y0) * i / 20f, x - (i % 5 == 0 ? 10 : 5), y0 + (y1 - y0) * i / 20f, 1, GM);
        // the red bracket over the top 15%
        p.Line(x + 6, y0, x + 6, y0 + (y1 - y0) * 0.15f, 3, Red);
        p.Line(x + 2, y0, x + 6, y0, 2, Red);
        float y = y1 - (y1 - y0) * f;
        Tri(p, x - 18, y, 12, 12, MathHelper.PiOver2, f > 0.85f ? Red : Wh);
        T(p, label, x, y1 + 14, 6.5f, TxtD, Align.Center);
        T(p, Pct(v), x, y1 + 30, 7, f > 0.85f ? Red : G, Align.Center);
    }

    private static void Compass(Pen p, Data d, float cx, float cy, float r)
    {
        // the rose turns so the nose is up
        for (int deg = 0; deg < 360; deg += 5)
        {
            double a = MathHelper.ToRadians(deg - d.Heading - 90);
            float l = deg % 30 == 0 ? 12 : deg % 10 == 0 ? 7 : 4;
            p.Line(cx + r * (float)Math.Cos(a), cy + r * (float)Math.Sin(a), cx + (r - l) * (float)Math.Cos(a), cy + (r - l) * (float)Math.Sin(a), 1, GM);
            if (deg % 30 == 0)
            {
                string s = deg == 0 ? "N" : deg == 90 ? "E" : deg == 180 ? "S" : deg == 270 ? "W" : (deg / 10).ToString(C);
                T(p, s, cx + (r - 24) * (float)Math.Cos(a), cy + (r - 24) * (float)Math.Sin(a), 6, deg % 90 == 0 ? Txt : TxtD, Align.Center);
            }
        }
        p.Arc(cx, cy, r, 0, 360, 1.5f, GM, 6);
        p.Arc(cx, cy, r * 0.62f, 0, 360, 1, GD, 8);
        p.Arc(cx, cy, r * 0.3f, 0, 360, 1, GD, 10);
        // hostile bearings in red on the rim
        foreach (var c in d.Contacts)
            if (c.Rel == 2) p.Arc(cx, cy, r + 6, c.Brg - 90 - 10, c.Brg - 90 + 10, 4, Red, 4);
        Tri(p, cx, cy - r - 12, 14, 12, MathHelper.Pi, Wh);
        // the contacts, by bearing and range
        foreach (var c in d.Contacts)
        {
            float rr = (float)Math.Min(1, Math.Sqrt(c.X * c.X + c.Y * c.Y));
            float x = cx + c.X / Math.Max(1e-4f, (float)Math.Sqrt(c.X * c.X + c.Y * c.Y)) * rr * (r - 16), y = cy - c.Y / Math.Max(1e-4f, (float)Math.Sqrt(c.X * c.X + c.Y * c.Y)) * rr * (r - 16);
            Tri(p, x, y, 12, 12, MathHelper.Pi / 4, Rel(c.Rel));
            Tri(p, x, y, 7, 7, MathHelper.Pi / 4, Bg);
        }
        // the ship at the middle
        Color sc = d.Hostile > 0 ? Red : G;
        p.Line(cx - 14, cy - 14, cx + 14, cy + 14, 4, sc);
        p.Line(cx - 14, cy + 14, cx + 14, cy - 14, 4, sc);
        T(p, Dist(d.Range), cx + r * 0.62f * 0.7f, cy + r * 0.62f * 0.7f + 6, 5.5f, TxtD, Align.Center);
    }

    // ------------------------------------------------------------------ drives and power

    private static void DrivesPanel(Pen p, Data d, double t)
    {
        var D = d.D; var P = d.P;
        bool dmg = D.DrivesDamaged > 0, axis = D.DrivesOffAxis > 0;
        Toggles(p, new[] { "DRV", "PWR", "RCS", "FEED", "AXIS", "DMG" },
            new[] { D.DrivesLit > 0 ? 2 : 0, P.ReactorsOn > 0 ? 1 : 0, P.Use[1] > 0.001 ? 1 : 0, D.Burn > 0.0001 && D.WaterL > 0 ? 1 : 0, axis ? 2 : D.DriveCount > 0 ? 1 : 0, dmg ? 2 : 0 },
            Cat.Drives, Cat.Reactors, Cat.Rcs, D.Electric ? Cat.Batteries : D.PropGas == "Hydrogen" ? Cat.Hydrogen : Cat.Water, Cat.Drives, Cat.Damaged);

        // the columns: up to four drive panels, then water and battery
        var cols = new List<(string L, float A, float B, int State, string V, string Sub, Color Ca)>();
        for (int i = 0; i < D.Drives.Count && cols.Count < 4; i++)
        {
            var dr = D.Drives[i];
            int st = dr.Integ < 0.999f || !dr.Aligned ? 3 : dr.On == 0 ? 2 : dr.Lit > 0 ? 1 : 0;
            string code = dr.Count > 1 ? "DRV" + dr.First + "-" + dr.Last : "DRV" + (dr.First > 0 ? dr.First : i + 1);
            cols.Add((code, dr.Thr, dr.Integ, st, st == 2 ? "OFF" : st == 3 && dr.Integ < 0.999f ? "DMG" : Pct(dr.Thr), dr.Force > 0 ? (dr.Force / 1000).ToString("0", C) + "k" : "--", Cy));
        }
        if (cols.Count == 0) cols.Add(("NO DRV", 0, 0, 2, "--", "", Cy));
        cols.Add((D.Prop, D.Water, float.NaN, D.Water < 0.1f ? 3 : 1, Pct(D.Water), D.WaterL > 0 ? (D.WaterL / 1000).ToString("0.0", C) + "kL" : "--", G));
        cols.Add(("BAT", P.Charge, float.NaN, P.Charge < 0.15f ? 3 : 4, Pct(P.Charge), P.Batteries > 0 ? P.BatMode : "--", G));
        int n = cols.Count;
        float step = 540f / n, bw = Math.Min(70, step - 20);
        for (int i = 0; i < n; i++)
        {
            var c = cols[i];
            float cx = 30 + step * (i + 0.5f), x0 = cx - bw / 2, y0 = 120, y1 = 430;
            // the lamp: filled lit, red ring off or damaged, cyan ring idle
            if (c.State == 1) p.Dot(cx, 84, 11, G);
            else { p.Dot(cx, 84, 11, c.State == 3 || c.State == 2 ? Red : Cy); p.Dot(cx, 84, 9, Bg); }
            p.Box(x0, y0, x0 + bw, y1, 1, GM);
            float h = y1 - y0 - 8;
            bool pair = !float.IsNaN(c.B);
            float w1 = pair ? (bw - 14) / 2 : bw - 30;
            float a = V01(c.A);
            p.Rect(x0 + 5, y1 - 4 - h * a, w1, h * a, A(c.State == 3 ? Red : c.Ca, 0.85f));
            if (pair)
            {
                float b = V01(c.B);
                p.Rect(x0 + 9 + w1, y1 - 4 - h * b, w1, h * b, A(b < 0.999f ? Red : GM, 0.85f));
            }
            else
            {
                // a small reserve gauge beside the fill
                p.Box(x0 + bw - 20, y1 - 4 - h * 0.25f, x0 + bw - 6, y1 - 4, 1, GD);
            }
            T(p, c.L, cx, 450, 7, Txt, Align.Center);
            T(p, c.V, cx, 468, 7, c.State == 3 || c.State == 2 ? Red : G, Align.Center);
            T(p, c.Sub, cx, 484, 5.5f, TxtD, Align.Center);
        }

        // the thrust ruler
        float rx0 = 40, rx1 = 560, ry = 530;
        p.Line(rx0, ry, rx1, ry, 1, GM);
        for (int i = 0; i <= 50; i++)
        {
            float x = rx0 + (rx1 - rx0) * i / 50f;
            p.Line(x, ry, x, ry - (i % 5 == 0 ? 10 : 5), 1, GM);
            if (i % 10 == 0) T(p, (i * 2).ToString(C), x, ry + 12, 5.5f, TxtD, Align.Center);
        }
        float thr = V01(D.Thr);
        Tri(p, rx0 + (rx1 - rx0) * thr, ry - 16, 12, 10, 0, G);
        if (D.Max > 0) Tri(p, rx1 - 4, ry - 28, 12, 10, MathHelper.Pi, Red);
        T(p, "THRUST  " + (D.Force / 1e6).ToString("0.0", C) + " / " + (D.Max / 1e6).ToString("0.0", C) + " MN    (CURRENT / MAX)", 300, ry + 30, 6.5f, TxtD, Align.Center);

        // the power table
        var rows = new (string L, string K, string V, string S, bool Bad)[]
        {
            ("REACTOR", "OUTPUT", MW(P.ReacMW), Pct(P.ReacLoad), P.ReacLoad > 0.9f),
            ("BATTERIES", P.BatOut >= P.BatIn ? "OUTPUT" : "INPUT", MW(Math.Abs(P.BatOut - P.BatIn)), P.Batteries == 0 ? "--" : Math.Abs(P.BatOut - P.BatIn) < 0.001 ? "IDLE" : P.BatMode, P.Charge < 0.15f),
            ("SOLAR", "OUTPUT", MW(P.SolarMW), P.Solars == 0 ? "--" : "OK", false),
            ("MAIN BUS", "LOAD", MW(P.Out), P.Load > 0.85f ? "HIGH" : "OK", P.Load > 0.85f),
            D.Electric ? ("DRIVE DRAW", "RATE", ReactorApp.Power((float)D.Draw), D.DrawMax > 0 ? Pct((float)(D.Draw / D.DrawMax)) : "--", false)
                : (D.Prop + " BURN", "RATE", D.Burn.ToString("0.0", C) + " L/s", FeedControl.Endurance(D.WaterL, D.Burn), D.WaterL > 0 && D.Burn > 0 && D.WaterL / D.Burn < 600),
        };
        for (int i = 0; i < rows.Length; i++)
        {
            float y = 594 + i * 20;
            T(p, rows[i].L, 40, y, 7, Txt);
            T(p, rows[i].K, 190, y, 6, TxtD);
            T(p, rows[i].V, 410, y, 7, Txt, Align.Right);
            T(p, rows[i].S, 450, y, 7, rows[i].Bad ? Red : G);
        }

        // the five-minute power trace
        float gx0 = 34, gx1 = 566, gy0 = 700, gy1 = 790;
        p.Box(gx0, gy0, gx1, gy1, 1, GD);
        T(p, "POWER  -  5 MIN", gx0 + 8, gy0 + 8, 5.5f, TxtD);
        T(p, "LIMIT", gx1 - 8, gy0 + 8, 5.5f, Red, Align.Right);
        double max = Math.Max(P.OutMax, 0.001);
        float ly = gy1 - (gy1 - gy0 - 8) * 0.95f;
        p.Line(gx0, ly, gx1, ly, 1, Red);
        var pts = d.Pwr.Last(60);
        int first = 60 - Math.Min(60, d.Samples);
        for (int i = Math.Max(1, first + 1); i < pts.Count; i++)
        {
            float xa = gx0 + (gx1 - gx0) * (i - 1) / 59f, xb = gx0 + (gx1 - gx0) * i / 59f;
            float ya = gy1 - 4 - (gy1 - gy0 - 8) * 0.95f * MathHelper.Clamp((float)(pts[i - 1] / max), 0, 1.05f);
            float yb = gy1 - 4 - (gy1 - gy0 - 8) * 0.95f * MathHelper.Clamp((float)(pts[i] / max), 0, 1.05f);
            p.Line(xa, ya, xb, yb, 1.5f, G);
        }
        Footer(p, "DRIVES", D.DrivesLit + " OF " + D.DriveCount + " LIT", axis ? "OFF AXIS " + D.DrivesOffAxis : "AXIS OK");
    }

    // ------------------------------------------------------------------ sensors

    private static void SensorsPanel(Pen p, Data d, double t)
    {
        T(p, "CONTACTS  " + d.Contacts.Count.ToString("00", C), 34, 40, 8, G);
        T(p, string.IsNullOrEmpty(d.Track) ? "NO TRK DATA" : "TRK  " + Clip(d.Track, 16) + "  " + Dist(d.TrackDist), 300, 40, 6.5f, string.IsNullOrEmpty(d.Track) ? TxtD : Red, Align.Center);
        var ui = ScreenUi.Now;
        int filter = ui?.Filter ?? -1;
        T(p, "FILT " + (filter < 0 ? "ALL" : filter == 2 ? "HOS" : filter == 0 ? "FRD" : "UNK"), 566, 40, 6.5f, filter < 0 ? TxtD : Rel(filter), Align.Right);
        // all, hostile, neutral, friendly, all
        if (ui?.Open != null) ScreenUi.Press(p, 488, 30, 84, 20, () => ui.Filter = ui.Filter < 0 ? 2 : ui.Filter - 1);
        var shown = filter < 0 ? d.Contacts : d.Contacts.FindAll(c => c.Rel == filter);
        var info = new (string K, string V, Color C)[]
        {
            ("ANT", d.Ant > 0 ? Dist(d.Ant) : "OFF", d.Ant > 0 ? Txt : Red), ("BCN", d.Bcn > 0 ? Dist(d.Bcn) : "--", Txt), ("LSR", d.Laser, d.Laser == "LINKED" ? G : Txt),
            ("SPD", Spd(d.Speed), Txt), ("HDG", ((int)d.Heading).ToString("000", C), Txt),
        };
        for (int i = 0; i < info.Length; i++) { T(p, info[i].K, 34, 70 + i * 17, 6, TxtD); T(p, info[i].V, 80, 70 + i * 17, 6, info[i].C); }
        T(p, "RNG", 470, 70, 6, TxtD); T(p, Dist(d.Range), 510, 70, 6, Txt);
        T(p, "MODE", 470, 87, 6, TxtD); T(p, d.AntennasOn > 0 ? "SCAN" : "PASSIVE", 510, 87, 6, Txt);

        // the radar plane, tilted
        float cx = 300, cy = 420, rx = 250, ry = 100;
        EllipseLine(p, cx, cy, rx, ry, 1.5f, d.Hostile > 0 ? Red : GM, 64);
        EllipseLine(p, cx, cy, rx * 2 / 3f, ry * 2 / 3f, 1, GD, 48);
        EllipseLine(p, cx, cy, rx / 3f, ry / 3f, 1, GD, 32);
        p.Line(cx - rx, cy, cx + rx, cy, 1, GDD); p.Line(cx, cy - ry, cx, cy + ry, 1, GDD);
        for (int i = 1; i <= 3; i++) T(p, Dist(d.Range * i / 3), cx + rx * i / 3f - 4, cy + 10, 5, TxtD, Align.Right);
        // the sweep: two lines turning
        double sw = t * 0.6;
        foreach (var off in new[] { -0.32, 0.32 })
        {
            double a = sw + off;
            p.Line(cx, cy, cx + rx * (float)Math.Sin(a), cy - ry * (float)Math.Cos(a), 1, A(G, 0.5f));
        }
        // the ship in the middle
        p.P.Ellipse(p.X + cx * p.K, p.Y + cy * p.K, 24 * p.K, 12 * p.K, A(Red, 0.85f));
        p.Line(cx - 8, cy - 5, cx + 8, cy + 5, 2.5f, Wh); p.Line(cx - 8, cy + 5, cx + 8, cy - 5, 2.5f, Wh);
        // the contacts on stalks
        foreach (var c in shown)
        {
            float px = cx + MathHelper.Clamp(c.X, -1, 1) * rx, py = cy - MathHelper.Clamp(c.Y, -1, 1) * ry;
            float sy = py - MathHelper.Clamp(c.U, -1, 1) * 120;
            var col = Rel(c.Rel);
            p.Line(px, py, px, sy, 1, A(col, 0.6f));
            p.Dot(px, py, 2, A(col, 0.6f));
            if (c.Rel == 2) { Tri(p, px, sy, 11, 11, MathHelper.Pi / 4, col); Tri(p, px, sy, 6, 6, MathHelper.Pi / 4, Bg); }
            else { Tri(p, px, sy, 14, 12, 0, col); Tri(p, px, sy + 1.5f, 7, 6, 0, Bg); }
            T(p, Clip(c.Name, 14) + "  " + Dist(c.Dist), px + 12, sy - 2, 5.5f, col);
        }
        // the alert box for the nearest hostile
        Contact h = null;
        foreach (var c in d.Contacts) if (c.Rel == 2 && (h == null || c.Dist < h.Dist)) h = c;
        if (h != null)
        {
            bool blink = ((int)(t * 2)) % 2 == 0;
            p.Rect(34, 200, 200, 60, A(Red, blink ? 0.85f : 0.65f));
            T(p, "HOSTILE", 44, 214, 7.5f, Wh);
            T(p, "BRG " + ((int)((h.Brg + 360) % 360)).ToString("000", C) + "   " + Dist(h.Dist), 44, 232, 6, Wh);
            T(p, h.Closing > 0.5 ? "CLOSING  " + h.Closing.ToString("0", C) + " m/s" : h.Closing < -0.5 ? "OPENING  " + (-h.Closing).ToString("0", C) + " m/s" : "STEADY", 44, 248, 6, Wh);
            p.Box(240, 200, 300, 260, 1.5f, Red);
            T(p, "ALERT", 270, 230, 6.5f, Red, Align.Center);
        }

        // the antennas' lamps
        int na = Math.Min(8, d.AntOn.Count);
        for (int i = 0; i < na; i++)
        {
            float x = 300 + (i - (na - 1) / 2f) * 22;
            p.Dot(x, 556, 8, d.AntOn[i] ? G : Red); p.Dot(x, 556, 6, Bg);
        }
        if (na == 0) T(p, "NO ANTENNAS", 300, 556, 6, Red, Align.Center);
        // buttons
        var btn = new (string L, bool On, Color C)[] { ("SCAN", d.AntennasOn > 0, G), ("LOCK", !string.IsNullOrEmpty(d.Track), Red), ("TRACK", d.Contacts.Count > 0, G) };
        for (int i = 0; i < 3; i++)
        {
            float x = 150 + i * 104;
            if (btn[i].On) p.Rect(x, 580, 92, 18, A(btn[i].C, 0.85f));
            if (i == 0) ScreenUi.Opens(p, x, 580, 92, 18, Cat.Comms);
            p.Box(x, 580, x + 92, 598, 1, btn[i].On ? btn[i].C : GD);
            T(p, btn[i].L, x + 46, 589, 6, btn[i].On ? Bg : TxtD, Align.Center);
        }
        // the contact list, nearest first
        p.Line(34, 620, 566, 620, 1, GD);
        T(p, "NAME", 40, 634, 5.5f, TxtD); T(p, "TYPE", 330, 634, 5.5f, TxtD); T(p, "RANGE", 470, 634, 5.5f, TxtD, Align.Right); T(p, "REL", 560, 634, 5.5f, TxtD, Align.Right);
        int top = ScreenUi.Scroll(p, "contacts", 34, 620, 566, 790, shown.Count, 7);
        for (int i = 0; i < Math.Min(7, shown.Count); i++)
        {
            var c = shown[top + i]; float y = 654 + i * 20; var col = Rel(c.Rel);
            T(p, Clip(c.Name, 26), 40, y, 6.5f, col);
            T(p, c.Kind, 330, y, 6, TxtD);
            T(p, Dist(c.Dist), 470, y, 6.5f, col, Align.Right);
            T(p, c.Rel == 2 ? "HOS" : c.Rel == 0 ? "FRD" : "UNK", 560, y, 6.5f, col, Align.Right);
        }
        if (shown.Count == 0) T(p, filter < 0 ? "NO CONTACTS IN RANGE" : "NONE WITH THIS FILTER", 300, 680, 7, TxtD, Align.Center);
        Footer(p, "SENSORS", "RELAY " + d.AntennasOn + (d.AntennasOn == 1 ? " ANTENNA" : " ANTENNAS"), d.Hostile > 0 ? d.Hostile + " HOSTILE" : "CH ALL");
    }

    // ------------------------------------------------------------------ systems

    private static void SystemsPanel(Pen p, Data d, double t)
    {
        var P = d.P; var D = d.D;
        // the sources
        var src = new (string L, float V, bool On, Color C)[]
        {
            ("REA", P.ReacLoad, P.ReactorsOn > 0, G), ("BAT", P.Charge, P.Batteries > 0, Cy), ("SOL", P.SolarMax > 0 ? (float)(P.SolarMW / P.SolarMax) : float.NaN, P.Solars > 0, Wh),
            (D.Prop, D.Water, !float.IsNaN(D.Water), G), ("O2", d.O2, !float.IsNaN(d.O2), Red),
        };
        for (int i = 0; i < 5; i++)
        {
            float cx = 70 + i * 115, cy = 72;
            var s = src[i];
            p.Arc(cx, cy, 24, 0, 360, 2, s.On ? s.C : GD, 10);
            double a = MathHelper.ToRadians(135 + 270 * V01(s.V));
            if (s.On) p.Line(cx, cy, cx + 18 * (float)Math.Cos(a), cy + 18 * (float)Math.Sin(a), 2, Wh);
            T(p, s.L, cx, cy + 36, 5.5f, TxtD, Align.Center);
            p.Line(cx, cy + 44, cx, 120, 1, GM);
        }
        p.Line(70, 120, 530, 120, 1, GM);
        p.Line(300, 120, 300, 134, 1, GM);
        p.Box(240, 134, 360, 154, 1.5f, G);
        T(p, "MAIN BUS  " + MW(P.Out), 300, 144, 6, G, Align.Center);
        p.Line(300, 154, 300, 166, 1, GM);
        p.Line(85, 166, 515, 166, 1, GM);
        var use = new (string L, double V, bool Bad)[] { ("DRIVES", P.Use[0], D.DrivesDamaged > 0), ("RCS", P.Use[1], false), ("LIFE", P.Use[2], d.Leaks > 0), ("OTHER", P.Use[3], false) };
        for (int i = 0; i < 4; i++)
        {
            float x = 30 + i * 140;
            p.Line(x + 55, 166, x + 55, 176, 1, GM);
            bool on = use[i].V > 0.0005;
            if (use[i].Bad) p.Rect(x, 176, 110, 20, A(Red, 0.85f));
            p.Box(x, 176, x + 110, 196, 1, use[i].Bad ? Red : on ? G : GD);
            ScreenUi.Opens(p, x, 176, 110, 20, i == 0 ? Cat.Drives : i == 1 ? Cat.Rcs : i == 2 ? Cat.Vents : (Cat?)null);
            T(p, use[i].L + " " + (on ? MW(use[i].V) : "--"), x + 55, 186, 5.5f, use[i].Bad ? Bg : on ? Txt : TxtD, Align.Center);
        }

        // ship info
        T(p, "SHIP", 34, 226, 7, G); T(p, "STATUS", 190, 226, 7, G); T(p, "ACT", 330, 226, 7, G);
        var info = new (string K, string V, bool Bad)[]
        {
            ("CORE", d.Core, false), ("CLASS", d.Class, false), ("MASS", d.Mass >= 1000 ? (d.Mass / 1000).ToString("#,0", C) + " t" : d.Mass.ToString("0", C) + " kg", false),
            ("CARGO", Pct(d.Cargo), d.Cargo > 0.95f), ("BLOCKS", d.Blocks.ToString("#,0", C), false), ("DAMAGED", d.Damaged.ToString(C), d.Damaged > 0),
            ("CONN", d.Docked ? "LOCKED" : "UNLOCKED", false), ("GEAR", d.Parked ? "LOCKED" : "UNLOCKED", false),
        };
        for (int i = 0; i < info.Length; i++)
        {
            float y = 252 + i * 19;
            T(p, info[i].K, 34, y, 6, TxtD);
            T(p, Clip(info[i].V, 14), 190, y, 6.5f, info[i].Bad ? Red : info[i].K == "CONN" && d.Docked ? G : Txt);
        }
        // alerts
        int at = ScreenUi.Scroll(p, "alerts", 320, 240, 490, 400, d.Alerts.Count, 8);
        for (int i = 0; i < Math.Min(8, d.Alerts.Count); i++)
        {
            var a = d.Alerts[at + i]; float y = 252 + i * 19;
            if (a.Box) p.Rect(326, y - 8, 160, 16, A(a.Level >= 2 ? Red : Cy, 0.85f));
            T(p, Clip(a.Text, 24), 332, y, 6, a.Box ? Bg : a.Level >= 2 ? Red : a.Level == 1 ? Wh : Txt);
        }
        if (d.Alerts.Count == 0) T(p, "ALL NOMINAL", 332, 252, 6, G);
        // two dials: room air and bus load
        Dial(p, 538, 274, 30, d.Air, "PRESS", true);
        Dial(p, 538, 372, 30, P.Load, "LOAD", false);

        // level bars
        var bars = new (string L, float V, Color C, bool Low)[]
        {
            ("O2", d.O2, G, d.O2 < 0.2f), (d.Gas2, d.Water, G, d.Water < 0.1f), ("ICE", d.Ice, G, d.Ice < 0.05f), ("FUEL", d.Fuel, Cy, d.Fuel < 0.1f), ("CARGO", d.Cargo, G, d.Cargo > 0.95f), ("AMMO", d.Ammo, G, d.Ammo < 0.2f),
        };
        for (int i = 0; i < 6; i++)
        {
            float x = 50 + i * 92, y0 = 440, y1 = 600;
            var b = bars[i];
            p.Box(x, y0, x + 26, y1, 1, GM);
            float f = V01(b.V);
            p.Rect(x + 4, y1 - 4 - (y1 - y0 - 8) * f, 18, (y1 - y0 - 8) * f, A(b.Low ? Red : b.C, 0.85f));
            T(p, float.IsNaN(b.V) ? "--" : ((int)Math.Round(b.V * 100)).ToString(C), x + 13, y0 - 12, 6, b.Low ? Red : Txt, Align.Center);
            T(p, b.L, x + 13, y1 + 14, 5.5f, TxtD, Align.Center);
        }

        // the event log
        int lt = ScreenUi.Scroll(p, "events", 30, 640, 570, 740, d.Log.Count, 5, 1, d.Log.Count - 5);
        for (int i = 0; i < Math.Min(5, d.Log.Count); i++)
        {
            var l = d.Log[lt + i];
            string s = l.Text; string time = s.Length > 9 && s[2] == ':' ? s.Substring(0, 8) : "", rest = time.Length > 0 ? s.Substring(9) : s;
            float y = 652 + i * 19;
            T(p, time, 34, y, 6, TxtD);
            T(p, Clip(rest.ToUpperInvariant(), 44), 120, y, 6, l.Col == 3 ? Red : l.Col == 2 ? Wing : l.Col == 1 ? G : Txt);
        }
        if (d.Log.Count == 0) T(p, "NO EVENTS", 34, 652, 6, TxtD);

        // the menu row
        var menu = new[] { "SYS", "NAV", "COMMS", "PWR", "EXIT" };
        for (int i = 0; i < 5; i++)
        {
            float x = 70 + i * 115;
            T(p, menu[i], x, 772, 6.5f, i == 0 ? G : TxtD, Align.Center);
            if (i == 0) p.Line(x - 24, 784, x + 24, 784, 2, G);
            ScreenUi.Goes(p, x - 40, 761, 80, 24, i == 1 ? ShipApps.AviFlight : i == 2 ? ShipApps.Comms : i == 3 ? ShipApps.AviDrives : null);
            if (i == 4 && ScreenUi.Now?.Back is Action back) ScreenUi.Press(p, x - 40, 761, 80, 24, back);
        }
        p.Line(30, 788, 570, 788, 1, GD);
        Footer(p, "SYSTEMS", d.Alerts.Count + (d.Alerts.Count == 1 ? " ALERT" : " ALERTS"), d.Leaks > 0 ? "LIFE SUPPORT DEGRADED" : "LIFE SUPPORT OK");
    }

    private static void Dial(Pen p, float cx, float cy, float r, float v, string label, bool lowBad)
    {
        bool bad = !float.IsNaN(v) && (lowBad ? v < 0.5f : v > 0.85f);
        p.Arc(cx, cy, r, 0, 360, 2, bad ? Red : GM, 8);
        p.Arc(cx, cy, r - 6, 135, 405, 1, GD, 10);
        double a = MathHelper.ToRadians(135 + 270 * V01(v));
        p.Line(cx, cy, cx + (r - 8) * (float)Math.Cos(a), cy + (r - 8) * (float)Math.Sin(a), 2, Wh);
        T(p, label, cx, cy - r - 10, 5.5f, TxtD, Align.Center);
        T(p, float.IsNaN(v) ? "--" : ((int)Math.Round(v * 100)).ToString(C), cx, cy + r * 0.5f, 6, bad ? Red : Txt, Align.Center);
    }
}
