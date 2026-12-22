using System;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The cockpit console set, drawn after one console in The Expanse: the two overhead lamp banks, the thrust control and
/// telemetry screens, the docking box and the reticle, the green propulsion board and the scanner station, and all of them
/// together as the whole console. Every lamp, bar and figure that can show something about the ship does. The reading
/// is in CockpitRead.cs; this file draws only, so the preview can run it.
/// </summary>
internal static partial class Cockpit
{
    /// <summary>The ship's functions the lamps and keys stand for.</summary>
    internal enum Fn { Drives, Rcs, Gyros, Damp, Reactors, Batteries, Solar, O2Gen, Vents, Tanks, Antennas, Beacons, Laser, Connectors, Gear, Lights, Doors, Weapons, Sensors, Cargo, Airlocks, Count }

    private static readonly string[] Short = { "DRIVE", "RCS", "GYRO", "DAMP", "REACT", "BATT", "SOLAR", "O2 GEN", "VENT", "TANK", "ANT", "BCN", "LASER", "CONN", "GEAR", "LIGHT", "DOOR", "WPN", "SENS", "CARGO", "AIRLK" };

    internal struct Lamp { public int Count, On, Bad; }

    internal sealed class Data
    {
        public double ReadAt = -100, SampleAt = -100;
        public string Ship = "";
        public readonly Lamp[] Fns = new Lamp[(int)Fn.Count];
        /// <summary>Fractions 0-1 (NaN = none aboard).</summary>
        public float Load = float.NaN, Bat = float.NaN, Water = float.NaN, O2 = float.NaN, Cargo = float.NaN, Hull = float.NaN, Reactor = float.NaN, Thr;
        public float LoadMW, LoadMaxMW, BatFlow;
        public string Prop = "WATER";
        /// <summary>Thrust in use each way 0-1 (forward, up, left, back, down, right) and the most, N.</summary>
        public readonly float[] Thrust = new float[6];
        public readonly double[] ThrustMax = new double[6];
        public float Speed, Accel;
        /// <summary>m/s along the seat's axes.</summary>
        public float Ahead, Right, Up;
        /// <summary>rad/s about the seat's axes, and the roll angle in radians (to gravity, else the ecliptic).</summary>
        public float PitchRate, YawRate, RollRate, Roll;
        public bool Docked, DockReady, Gear, Dampeners;
        public string Target;
        public double TargetDist = -1;
        /// <summary>Where the target lies from the nose (right, down; 1 = 90 degrees off), when HasBearing.</summary>
        public float Bx, By;
        public bool HasBearing;
        public int WeaponsReady, Damaged;
        /// <summary>A sample a second, oldest first.</summary>
        public const int Samples = 32;
        public readonly float[] HLoad = new float[Samples], HFlow = new float[Samples], HThr = new float[Samples];
        public int HN;
    }

    /// <summary>A painter that takes note of where the clickable keys are drawn (the virtual screens'; an LCD's doesn't).</summary>
    internal interface IZones
    {
        void Zone(float x, float y, float w, float h, int fn);
        /// <summary>A button that does something to the screen itself.</summary>
        void Press(float x, float y, float w, float h, Action press);
        /// <summary>A part the mouse wheel scrolls: +1 for a notch up, -1 down.</summary>
        void Wheel(float x, float y, float w, float h, Action<int> turn);
    }

    /// <summary>The keys the mouse can press: the ones the game has a key of its own for.</summary>
    internal static bool CanClick(Fn f) => f == Fn.Damp || f == Fn.Lights || f == Fn.Gear || f == Fn.Connectors || f == Fn.Antennas;

    private static void Hot(Pen p, float x, float y, float w, float h, Fn f)
    {
        if (!CanClick(f)) ScreenUi.Opens(p, x, y, w, h, ListOf(f));
        else if (y <= p.MaxY) (p.P as IZones)?.Zone(p.X + x * p.K, p.Y + y * p.K, w * p.K, h * p.K, (int)f);
    }

    /// <summary>The blocks behind a key the game has no key of its own for.</summary>
    private static Cat? ListOf(Fn f)
    {
        switch (f)
        {
            case Fn.Drives: return Cat.Drives;
            case Fn.Rcs: return Cat.Rcs;
            case Fn.Gyros: return Cat.Gyros;
            case Fn.Reactors: return Cat.Reactors;
            case Fn.Batteries: return Cat.Batteries;
            case Fn.Solar: return Cat.Solar;
            case Fn.O2Gen: return Cat.Generators;
            case Fn.Vents: return Cat.Vents;
            case Fn.Tanks: return Cat.Water;
            case Fn.Beacons: case Fn.Laser: return Cat.Comms;
            case Fn.Doors: return Cat.Doors;
            case Fn.Weapons: return Cat.Weapons;
            case Fn.Sensors: return Cat.Sensors;
            case Fn.Cargo: return Cat.Cargo;
            case Fn.Airlocks: return Cat.Airlocks;
            default: return null;
        }
    }

    public const int OverheadL = 0, OverheadR = 1, ThrustCtl = 2, Telemetry = 3, Docking = 4, Reticle = 5, Board = 6, Scanner = 7, Whole = 8, Columns = 9;

    private static readonly Color Bg = new Color(4, 6, 10), Plate = new Color(16, 22, 30), PlateHi = new Color(44, 56, 70), Line = new Color(196, 214, 236),
        Dim = new Color(84, 100, 124), Cy = new Color(70, 214, 236), Blue = new Color(44, 132, 196), BlueD = new Color(18, 46, 74), Cream = new Color(232, 220, 186),
        CreamD = new Color(86, 82, 70), Red = new Color(228, 72, 94), RedD = new Color(96, 30, 44), Green = new Color(22, 128, 104), GreenD = new Color(8, 44, 40),
        Lime = new Color(150, 232, 132), LimeD = new Color(48, 92, 52), Yellow = new Color(196, 224, 110), Wh = new Color(236, 242, 250), Metal = new Color(120, 132, 140);

    private static Vector2 Size(int which)
    {
        switch (which)
        {
            case OverheadL: case OverheadR: return new Vector2(900, 620);
            case Docking: case Reticle: return new Vector2(900, 580);
            case Scanner: return new Vector2(900, 640);
            case Whole: return new Vector2(1080, 1390);
            case Columns: return new Vector2(640, 960);
            default: return new Vector2(900, 600);
        }
    }

    /// <summary>One screen of the set, or the whole console, into W x H, letterboxed.</summary>
    public static void Draw(IPaint p, Data d, int which, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        var size = Size(which);
        float k = Math.Min(W / size.X, H / size.Y);
        var pen = new Pen { P = p, K = k, X = x0 + (W - size.X * k) / 2, Y = y0 + (H - size.Y * k) / 2, MaxY = size.Y };
        if (which == Whole) Console(pen, d, t);
        else Screen(pen, d, which, t);
    }

    private static void Screen(Pen pen, Data d, int which, double t)
    {
        switch (which)
        {
            case OverheadL: Overhead(pen, d, false, t); break;
            case OverheadR: Overhead(pen, d, true, t); break;
            case ThrustCtl: Thruster(pen, d, t); break;
            case Telemetry: Chart(pen, d, t); break;
            case Docking: Box(pen, d, t); break;
            case Reticle: Rings(pen, d, t); break;
            case Board: Systems(pen, d, t); break;
            case Scanner: Scan(pen, d, t); break;
            case Columns: Reserves(pen, d, t); break;
        }
    }

    // ------------------------------------------------------------------ helpers

    private static void T(Pen p, string s, float x, float y, float px, Color c, Align a = Align.Left)
    {
        if (!string.IsNullOrEmpty(s)) p.Text(s, x, y - px * 0.55f, px, c, a, true);
    }

    private static double Deg(double rad) => rad * 180 / Math.PI;
    private static float V(float v) => float.IsNaN(v) ? 0 : MathHelper.Clamp(v, 0, 1);
    private static string Pc(float v) => float.IsNaN(v) ? "--" : ((int)Math.Round(V(v) * 100)).ToString(C);
    private static string N(double v, string f = "0") => v.ToString(f, C);

    /// <summary>0 none aboard, 1 off, 2 on, 3 damaged.</summary>
    private static int State(Data d, Fn f)
    {
        var l = d.Fns[(int)f];
        return l.Bad > 0 ? 3 : l.Count == 0 ? 0 : l.On > 0 ? 2 : 1;
    }

    private static bool Blink(double t) => t * 2 % 2 < 1.2;

    private static float Noise(int i, double t)
    {
        uint x = (uint)(i * 2654435761u + (uint)(t * 3) * 40503u);
        x ^= x >> 13; x *= 0x5bd1e995; x ^= x >> 15;
        return (x & 0xFFFF) / 65536f;
    }

    private static void Ring(Pen p, float x, float y, float r, float w, Color c) => p.Arc(x, y, r, 0, 360, w, c, 9);

    // ------------------------------------------------------------------ the overhead banks

    /// <summary>A row of an overhead bank: a level strip across the bank, its contents (laid out between A and B)
    /// stretched to fill it.</summary>
    private struct Row
    {
        public Pen P; public float Y, A, B;
        private float Sx => 832 / (B - A);
        public float M(float x) => 34 + (x - A) * Sx;
        public void Fill(float x, float w, float dy, float h, Color c) => P.Rect(M(x), Y + dy - h / 2, w * Sx, h, c);
        public void Frame(float x, float w, float dy, float h, Color c, float th = 3) => P.Box(M(x), Y + dy - h / 2, M(x) + w * Sx, Y + dy + h / 2, th, c);
        public void Wedge(float x, float w, float dy, float h, Color c, bool right)
        {
            // a triangle end cap: rows of shortening lines
            for (int i = 0; i < 9; i++)
            {
                float f = i / 9f, len = w * (1 - f);
                float sx = right ? x + w - len : x;
                Fill(sx, len, dy - h / 2 + h * (right ? 1 - f : f), h / 9 + 1, c);
            }
        }
    }

    private static Color KeyColor(Data d, Fn f, bool cream, double t)
    {
        int s = State(d, f);
        if (s == 3) return Blink(t) ? Red : RedD;
        if (s == 2) return cream ? Cream : Cy;
        return s == 1 ? (cream ? CreamD : BlueD) : Plate;
    }

    private static void Key(Row r, Data d, float x, float w, float dy, float h, Fn f, bool cream, double t, bool label = true)
    {
        var c = KeyColor(d, f, cream, t);
        Hot(r.P, r.M(x), r.Y + dy - h / 2, r.M(x + w) - r.M(x), h, f);
        r.Fill(x, w, dy, h, c);
        r.Frame(x, w, dy, h, Dim, 2);
        if (label) T(r.P, Short[(int)f], r.M(x + w / 2), r.Y + dy, Math.Min(h * 0.5f, w / 4.2f), State(d, f) == 2 ? Bg : Line, Align.Center);
    }

    private static void Backing(Row r, float h)
    {
        r.P.Rect(16, r.Y - h / 2, 868, h, Plate);
        r.P.Box(16, r.Y - h / 2, 884, r.Y + h / 2, 3, PlateHi);
    }

    private static void Knob(Pen p, float x, float y, float r, float f, Color c, double t)
    {
        p.Dot(x, y, r, Plate);
        Ring(p, x, y, r * 0.92f, r * 0.12f, BlueD);
        p.Arc(x, y, r * 0.92f, -90, -90 + 360 * V(f), r * 0.14f, c, 9);
        Ring(p, x, y, r * 0.52f, r * 0.2f, c);
        double a = t * 0.8;
        p.Dot(x + r * 0.52f * (float)Math.Cos(a), y + r * 0.52f * (float)Math.Sin(a), r * 0.1f, Wh);
    }

    private static void Overhead(Pen p, Data d, bool right, double t)
    {
        // the rows' layout widths, stretched to the same edges
        float[,] span = right ? new float[,] { { 198, 768 }, { 110, 798 }, { 72, 866 }, { 102, 890 }, { 90, 860 } }
                              : new float[,] { { 24, 712 }, { 34, 730 }, { 24, 746 }, { 62, 763 } };
        Row R(int i) => new Row { P = p, Y = right ? 68 + i * 121 : 92 + i * 146, A = span[i, 0], B = span[i, 1] };
        if (!right)
        {
            // row 1: the pad block (eight functions in blue and cream), a wedge and the load knob
            var r = R(0); Backing(r, 100);
            for (int i = 0; i < 16; i++) r.Fill(40 + (i / 8) * 100, 50 + 40 * Noise(i, 0), -32 + (i % 8) * 9, 4, i < (int)(V(d.Load) * 16 + 0.5f) ? Line : Dim);
            Fn[] pads = { Fn.Drives, Fn.Rcs, Fn.Reactors, Fn.Batteries, Fn.Gyros, Fn.Solar };
            for (int i = 0; i < 6; i++) Key(r, d, 250 + (i % 3) * 110, 102, -28 + (i / 3) * 34, 30, pads[i], i % 3 == 1, t);
            r.Fill(250, 322, 34, 16, KeyColor(d, Fn.Tanks, false, t));
            r.Wedge(590, 60, 6, 60, Blue, false);
            Knob(p, r.M(680), r.Y + 20, 30, d.Load, Cy, t);

            // row 2: two lines of lamp keys
            r = R(1); Backing(r, 92);
            Fn[] a = { Fn.Antennas, Fn.Beacons, Fn.Laser, Fn.Sensors, Fn.Doors, Fn.Vents, Fn.O2Gen };
            Fn[] b = { Fn.Lights, Fn.Connectors, Fn.Gear, Fn.Cargo, Fn.Tanks, Fn.Damp, Fn.Weapons };
            for (int i = 0; i < 7; i++)
            {
                Key(r, d, 36 + i * 96, 76, -20, 32, a[i], i < 2, t);
                Key(r, d, 36 + i * 96, 76, 20, 32, b[i], i == 6, t);
            }
            r.Wedge(712, 18, 12, 40, Blue, false);

            // row 3: the toggle ladder: one toggle a function, up when on
            r = R(2); Backing(r, 86);
            r.Wedge(24, 26, 0, 56, Blue, true);
            for (int i = 0; i < 17; i++)
            {
                float x = 60 + i * 38;
                int st = State(d, (Fn)i);
                Hot(p, r.M(x), r.Y - 30, r.M(x + 26) - r.M(x), 60, (Fn)i);
                r.Frame(x, 26, 0, 46, Line, 2);
                float ky = st >= 2 ? -24 : 24;
                p.Line(r.M(x + 13), r.Y, r.M(x + 13), r.Y + ky, 5, Line);
                p.Dot(r.M(x + 13), r.Y + ky, 9, st == 3 ? Red : st == 2 ? Wh : Dim);
            }
            r.Wedge(716, 30, 0, 56, Blue, false);

            // row 4: the corner panel: a ring, two read-outs and the round keys
            r = R(3); Backing(r, 112);
            r.Wedge(62, 40, -30, 34, Blue, false);
            r.Wedge(66, 60, 24, 52, Blue, true);
            Knob(p, r.M(150), r.Y - 12, 36, d.Bat, Cy, -t);
            r.Frame(205, 150, 0, 86, Line, 2);
            float[] vals = { d.Bat, d.Water, d.O2, d.Cargo };
            for (int i = 0; i < 4; i++)
            {
                r.Fill(215, 130, -30 + i * 20, 8, BlueD);
                r.Fill(215, Math.Max(1, 130 * V(vals[i])), -30 + i * 20, 8, Line);
            }
            r.Frame(375, 140, 0, 86, Line, 2);
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 12; i++)
                {
                    float x = 385 + i * 10;
                    float h = (j == 0 ? d.Thr : j == 1 ? V(d.Load) : V(d.Reactor)) * 14 * (0.5f + Noise(i + j * 20, t));
                    r.Fill(x, 10, -26 + j * 26 - h * 0.5f, 3, Line);
                }
            Fn[] round = { Fn.Reactors, Fn.Drives, Fn.Damp, Fn.Connectors };
            float[,] at = { { 560, 22 }, { 600, -8 }, { 645, 22 }, { 692, 22 } };
            for (int i = 0; i < 4; i++)
            {
                float x = r.M(at[i, 0]), y = r.Y + at[i, 1];
                Hot(p, x - 22, y - 22, 44, 44, round[i]);
                p.Dot(x, y, 20, KeyColor(d, round[i], false, t));
                Ring(p, x, y, 20, 3, Cy);
                T(p, Short[(int)round[i]], x, y, 9, State(d, round[i]) == 2 ? Bg : Line, Align.Center);
            }
            r.Wedge(735, 28, 0, 40, Blue, false);
        }
        else
        {
            // row 1: the caution keys
            var r = R(0); Backing(r, 70);
            r.Wedge(198, 26, 6, 42, Blue, false);
            Fn[] top3 = { Fn.Weapons, Fn.Sensors, Fn.Lights };
            for (int i = 0; i < 3; i++) Key(r, d, 250 + i * 104, 90, 0, 42, top3[i], true, t);
            for (int i = 0; i < 2; i++)
            {
                float x = 580 + i * 100;
                bool lit = i == 0 ? d.Damaged == 0 : d.DockReady || d.Docked;
                r.Fill(x, 88, 0, 42, lit ? Green : GreenD);
                T(p, i == 0 ? "HULL" : "DOCK", r.M(x + 44), r.Y, 20, lit ? Wh : Dim, Align.Center);
            }

            // row 2: the scope ring, a wedge with a 3 x 3 pad and the end knob
            r = R(1); Backing(r, 104);
            float cx = r.M(180), cy = r.Y;
            Knob(p, cx, cy, 46, d.Thr, Cy, t * 1.6);
            p.Arc(cx, cy, 66, 130, 230, 8, Cy); p.Arc(cx, cy, 66, -50, 50, 8, Cy);
            r.Wedge(330, 90, 4, 84, Blue, true);
            for (int i = 0; i < 9; i++)
            {
                float x = 440 + (i % 3) * 78, dy = -30 + (i / 3) * 30;
                r.Frame(x, 68, dy, 24, Line, 2);
                T(p, i < d.WeaponsReady ? "RDY" : (i < d.Fns[(int)Fn.Weapons].Count ? "---" : ""), r.M(x + 34), r.Y + dy, 15, i < d.WeaponsReady ? Wh : Dim, Align.Center);
            }
            Knob(p, r.M(760), r.Y, 34, d.Hull, Cy, -t);

            // row 3: the long keyboard: white keys for the thrust each way, then the check grid
            r = R(2); Backing(r, 96);
            r.Wedge(72, 40, 0, 70, Blue, false);
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 6; i++)
                {
                    float x = 130 + i * 68, dy = -28 + j * 28;
                    bool lit = d.Thrust[i] > j / 3f + 0.02f;
                    r.Fill(x, 58, dy, 22, lit ? Line : Plate);
                    r.Frame(x, 58, dy, 22, Line, 2);
                }
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 9; i++)
                {
                    float x = 560 + i * 34, dy = -31 + j * 21;
                    r.Frame(x, 26, dy, 15, (i + j * 9) < V(d.Cargo) * 36 ? Line : Dim, 2);
                    if ((i + j * 9) < V(d.Cargo) * 36) r.Fill(x + 5, 16, dy, 6, Line);
                }

            // row 4: the reactor knob, two striped blocks round the drive letter, and a lit read-out
            r = R(3); Backing(r, 96);
            Knob(p, r.M(140), r.Y, 38, d.Reactor, Cy, t);
            for (int k = 0; k < 2; k++)
            {
                float x = 240 + k * 230;
                for (int i = 0; i < 6; i++) r.Fill(x, 100, -30 + i * 12, 7, i < (int)(V(k == 0 ? d.Water : d.O2) * 6 + 0.5f) ? Wh : Dim);
            }
            r.Frame(365, 80, 0, 76, Line, 3);
            T(p, State(d, Fn.Drives) == 2 ? "F" : "-", r.M(405), r.Y, 54, Wh, Align.Center);
            var r2 = r;
            r2.Fill(735, 130, 0, 46, BlueD); r2.Frame(735, 130, 0, 46, Cy, 3);
            T(p, N(d.Speed) + " M/S", r2.M(800), r2.Y, 22, Wh, Align.Center);

            // row 5: the bottom tray: the function keys in pairs, three hex keys and the text lines
            r = R(4); Backing(r, 110);
            r.Wedge(90, 40, -22, 36, Blue, false); r.Wedge(820, 40, -22, 36, Blue, true);
            Fn[] bottom = { Fn.Drives, Fn.Rcs, Fn.Reactors, Fn.Batteries, Fn.Solar, Fn.O2Gen, Fn.Vents, Fn.Tanks, Fn.Antennas, Fn.Laser, Fn.Connectors, Fn.Gear };
            for (int i = 0; i < 12; i++) Key(r, d, 145 + (i / 2) * 110, 100, -30 + (i % 2) * 28, 22, bottom[i], false, t);
            for (int i = 0; i < 3; i++)
            {
                float x = r.M(250 + i * 52), y = r.Y + 32 + (i == 1 ? -6 : 0);
                p.Dot(x, y, 18, Cy); p.Dot(x, y, 8, Wh);
            }
            for (int i = 0; i < 3; i++) r.Fill(430, 260 - i * 50, 22 + i * 13, 6, Dim);
        }
    }

    // ------------------------------------------------------------------ thrust control

    private static void Thruster(Pen p, Data d, double t)
    {
        T(p, "THRUSTER CONTROL", 30, 34, 22, Line);
        T(p, "RCS CONTROL SYSTEM", 580, 34, 22, Line);
        // four groups: the drives, then the RCS fore and aft, side to side, up and down
        string[] names = { "MAIN DRIVE OUTPUT", "RCS FORE / AFT", "RCS LATERAL", "RCS VERTICAL" };
        float[] f = { d.Thr, Math.Max(d.Thrust[0], d.Thrust[3]), Math.Max(d.Thrust[2], d.Thrust[5]), Math.Max(d.Thrust[1], d.Thrust[4]) };
        p.Box(26, 54, 520, 246, 4, Line);
        for (int i = 0; i < 4; i++)
        {
            float y = 64 + i * 45;
            p.Box(38, y, 430, y + 36, 3, Line);
            p.Rect(43, y + 5, Math.Max(2, 382 * V(f[i])), 26, Blue);
            T(p, names[i], 52, y + 18, 18, Wh);
            T(p, Pc(f[i]) + "%", 420, y + 18, 18, Wh, Align.Right);
            p.Box(442, y, 508, y + 36, 3, Line);
            T(p, "T" + (i + 1), 475, y + 18, 18, f[i] > 0.01f ? Wh : Dim, Align.Center);
        }
        // the two tall propellant columns
        p.Box(576, 54, 874, 246, 4, Line);
        float[] tank = { d.Water, d.O2 };
        for (int k = 0; k < 2; k++)
        {
            float x = 600 + k * 140;
            p.Box(x, 66, x + 112, 208, 3, Line);
            int lit = (int)(V(tank[k]) * 22 + 0.5f);
            for (int i = 0; i < 22; i++)
            {
                float y = 202 - i * 6.1f;
                bool on = i < lit;
                p.Rect(x + 10, y - 2, 92, 4, on ? Color.Lerp(Blue, Cy, i / 22f) : new Color(14, 30, 48));
                if (on) p.Rect(x + 14 + 70 * Noise(i + k * 30, t), y - 2, 12, 4, Wh);
            }
            T(p, (k == 0 ? d.Prop : "OXYGEN") + " " + Pc(tank[k]), x + 56, 228, 16, Line, Align.Center);
        }
        // the output wave: the thrust over the last half minute, mirrored
        p.Box(26, 262, 874, 350, 4, Line);
        for (int i = 0; i < 160; i++)
        {
            int s = i * Data.Samples / 160;
            float v = s < d.HN ? d.HThr[s] : 0;
            float h = 3 + (8 + 52 * v) * Noise(i, t) * (0.35f + 0.65f * Math.Abs((float)Math.Sin(i * 0.23 + t * 0.7)));
            p.Rect(40 + i * 5.1f, 320 - h / 2, 3, h, Dim);
        }
        // eight columns of figures, paired: the thrust each way, then the turning
        string[] head = { "FWD", "AFT", "PORT", "STBD", "DORSAL", "VENTRAL", "PITCH", "YAW" };
        int[] way = { 0, 3, 2, 5, 1, 4 };
        for (int i = 0; i < 8; i++)
        {
            float x = 36 + i * 105;
            p.Box(x + 4, 368, x + 96, 392, 2, Line);
            T(p, head[i], x + 50, 380, 15, Wh, Align.Center);
            p.Line(x + 4, 400, x + 4, 550, 3, Line); p.Line(x + 4, 400, x + 18, 400, 3, Line);
            p.Line(x + 96, 400, x + 96, 550, 3, Line); p.Line(x + 82, 400, x + 96, 400, 3, Line);
            string[] rows;
            if (i < 6)
            {
                int w = way[i];
                double max = d.ThrustMax[w];
                rows = new[]
                {
                    Pc(d.Thrust[w]) + "%", Force(max * d.Thrust[w]), "MAX", Force(max),
                    "ACC", N(d.Accel, "0.0"), max > 0 ? "AVAIL" : "NONE",
                };
            }
            else
            {
                float rate = i == 6 ? d.PitchRate : d.YawRate;
                rows = new[] { "RATE", N(Deg(rate), "0.0"), "DEG/S", "ROLL", N(Deg(d.RollRate), "0.0"), "GYRO", d.Fns[(int)Fn.Gyros].On.ToString(C) };
            }
            for (int r = 0; r < rows.Length; r++) T(p, rows[r], x + 50, 416 + r * 20, 15, r == 0 ? Wh : Line, Align.Center);
        }
        for (int i = 0; i < 4; i++)
        {
            float x = 40 + i * 210;
            p.Line(x, 566, x + 197, 566, 3, Line);
            p.Line(x, 550, x, 566, 3, Line); p.Line(x + 197, 550, x + 197, 566, 3, Line);
        }
    }

    private static string Force(double n) => n >= 1e9 ? N(n / 1e9, "0.0") + "GN" : n >= 1e6 ? N(n / 1e6, "0.0") + "MN" : N(n / 1e3) + "kN";

    // ------------------------------------------------------------------ telemetry

    private static void Chart(Pen p, Data d, double t)
    {
        T(p, "POWER", 40, 30, 18, Line); T(p, "FLOW", 180, 30, 18, Dim); T(p, "THRUST", 290, 30, 18, Dim); T(p, "LOAD " + Pc(d.Load) + "%", 430, 30, 18, Dim);
        T(p, d.Ship.Length > 20 ? d.Ship.Substring(0, 20) : d.Ship, 860, 30, 18, Line, Align.Right);
        float[] grid = { 52, 82, 122, 152, 188, 224, 262 };
        for (int i = 0; i < grid.Length; i++) p.Rect(30, grid[i], 840, i == 1 || i == 6 ? 5 : 3, i < 2 ? Line : Dim);
        // candles: each second of power load, from the last value to this one; red while the batteries drain
        const int n = Data.Samples;
        for (int i = 0; i < n; i++)
        {
            bool have = i < d.HN;
            float a = have ? d.HLoad[Math.Max(0, i - 1)] : 0, b = have ? d.HLoad[i] : 0, flow = have ? d.HFlow[i] : 0;
            float mid = 172 - (a + b) * 0.5f * 70;
            float body = 16 + Math.Abs(b - a) * 120 + Noise(i + 7, 0) * 22;
            float x = 42 + i * 26;
            var c = flow < -0.001f ? Red : Cy;
            if (!have) { p.Rect(x, 168, 8, 8, Dim); continue; }
            p.Line(x + 4, mid - body * 0.5f - 12, x + 4, mid + body * 0.5f + 12, 2, c);
            p.Rect(x, mid - body * 0.5f, 9, body, c);
        }
        // the blocks under them: thrust in use, second by second
        for (int i = 0; i < n; i++)
        {
            float v = i < d.HN ? d.HThr[i] : 0;
            float x = 36 + i * 26;
            int blocks = 1 + (int)(v * 5 + Noise(i, 0) * 1.5f);
            for (int b = 0; b < blocks; b++) p.Rect(x, 334 - b * 13, 23, 10, b == blocks - 1 ? Cy : Blue);
        }
        p.Rect(30, 348, 840, 3, Line);
        for (int i = 0; i < 11; i++) p.Rect(44 + i * 80, 362, 13, 13, i <= (int)(t * 2) % 11 ? Wh : Dim);
        T(p, N(d.LoadMW, "0.0") + " / " + N(d.LoadMaxMW, "0.0") + " MW", 866, 392, 18, Line, Align.Right);
        // seven columns of segments
        string[] head = { d.Prop, "O2", "BATT", "CARGO", "HULL", "REACT", "THRUST" };
        float[] f = { d.Water, d.O2, d.Bat, d.Cargo, d.Hull, d.Reactor, d.Thr };
        for (int i = 0; i < 7; i++)
        {
            float x = 66 + i * 112;
            int lit = (int)(V(f[i]) * 9 + 0.5f);
            for (int s = 0; s < 9; s++)
            {
                bool on = s < lit;
                p.Rect(x, 540 - s * 15.5f, 98, 11, on ? (Noise(i * 11 + s, 0) > 0.6f ? Cy : Blue) : new Color(10, 30, 50));
                if (on && s == lit - 1) p.Rect(x + 8, 543 - s * 15.5f, 82, 4, Wh);
            }
            T(p, head[i] + " " + Pc(f[i]), x + 49, 572, 15, Line, Align.Center);
        }
    }

    // ------------------------------------------------------------------ the docking box

    private static void Glyphs(Pen p, float x, float y, Data d)
    {
        p.Arc(x + 46, y, 30, 140, 220, 9, State(d, Fn.Rcs) == 2 ? Line : Dim);
        p.Line(x + 40, y - 18, x + 40, y + 18, 8, Line);
        p.Line(x + 54, y - 18, x + 66, y + 18, 6, Line);
        p.Arc(x + 104, y + 6, 30, 200, 270, 10, State(d, Fn.Gyros) == 2 ? Line : Dim);
        p.Box(x + 112, y - 4, x + 138, y + 18, 4, Line);
    }

    /// <summary>The docking box, drawn as a vector monitor would: every shape in glowing strokes, nothing filled.</summary>
    private static void Box(Pen p, Data d, double t)
    {
        Color A(Color c, float a) => new Color(c.R, c.G, c.B, (int)(255 * a));
        // a stroke: a faint wide halo under a bright thinner line
        void S(float x1, float y1, float x2, float y2, float w, Color c) { p.Line(x1, y1, x2, y2, w * 2.4f, A(c, 0.16f)); p.Line(x1, y1, x2, y2, w, c); }
        void Arc(float x, float y, float r, float a0, float a1, float w, Color c) { p.Arc(x, y, r, a0, a1, w * 2.4f, A(c, 0.16f), 6); p.Arc(x, y, r, a0, a1, w, c, 6); }
        void Frame(float x0, float y0, float x1, float y1, float w, Color c) { S(x0, y0, x1, y0, w, c); S(x1, y0, x1, y1, w, c); S(x1, y1, x0, y1, w, c); S(x0, y1, x0, y0, w, c); }
        void X(float x, float y, float r, float w, Color c) { S(x - r, y - r * 0.7f, x + r, y + r * 0.7f, w, c); S(x - r, y + r * 0.7f, x + r, y - r * 0.7f, w, c); }

        Frame(14, 14, 886, 566, 2, Dim);
        // the corner arcs and the side scale (the speed)
        Arc(98, 70, 46, 130, 230, 7, Line); Arc(124, 70, 46, 130, 230, 7, Dim);
        Arc(10, 250, 72, -55, 55, 6, Line); Arc(10, 250, 58, -55, 55 - 110 * (1 - Math.Min(1, d.Speed / 100f)), 5, Cy);
        T(p, N(d.Speed, d.Speed < 10 ? "0.0" : "0") + " M/S", 40, 352, 22, Line);
        X(230, 78, 56, 2, Dim); X(670, 78, 56, 2, Dim);
        X(230, 428, 56, 2, Dim); X(670, 428, 56, 2, Dim);

        // where to steer: the locked target's bearing, else the way you're drifting
        float ox = 0, oy = 0;
        float speed = Math.Max(0.5f, d.Speed);
        if (d.HasBearing) { ox = MathHelper.Clamp(d.Bx * 1.6f, -1, 1); oy = MathHelper.Clamp(d.By * 1.6f, -1, 1); }
        else if (d.Speed > 0.3f) { ox = MathHelper.Clamp(d.Right / speed, -1, 1); oy = MathHelper.Clamp(-d.Up / speed, -1, 1); }
        float cx = 450 + ox * 170, cy = 252 + oy * 110;
        float skew = MathHelper.Clamp(d.YawRate * 1.5f, -0.5f, 0.5f) + 0.16f;
        float roll = MathHelper.Clamp(d.RollRate * 0.4f, -0.25f, 0.25f);
        Vector2 P(float x, float y) => new Vector2(cx + x - y * roll, cy + y * (1 + (x / 240f) * skew) + x * roll);
        void L(float x1, float y1, float x2, float y2, float w, Color c) { var a = P(x1, y1); var b = P(x2, y2); S(a.X, a.Y, b.X, b.Y, w, c); }
        var frame = d.Docked ? Lime : d.DockReady ? (Blink(t) ? Lime : Cy) : Cy;
        L(-206, -54, 206, -54, 5, frame); L(206, -54, 206, 54, 5, frame); L(206, 54, -206, 54, 5, frame); L(-206, 54, -206, -54, 5, frame);
        L(-176, -26, 60, -26, 3, frame); L(60, -26, 60, 26, 3, frame); L(60, 26, -176, 26, 3, frame); L(-176, 26, -176, -26, 3, frame);
        // the stripes: how fast you're closing (lit), sliding while you move
        int lit = (int)Math.Min(8, Math.Ceiling(Math.Abs(d.Ahead) / 2.5f));
        float slide = (float)(t * Math.Sign(d.Ahead) * Math.Min(3, Math.Abs(d.Ahead) / 5) % 1);
        for (int i = 0; i < 8; i++) L(74 + i * 17, -46, 74 + i * 17 + slide * 4, 46, 4, i < lit ? frame : BlueD);
        // the centre cross stays put: line the box up on it
        X(450, 252, 30, 3, Line); Frame(436, 242, 464, 262, 2, Dim);

        string what = d.Docked ? "LOCKED" : d.DockReady ? "IN RANGE" : d.HasBearing ? "TGT " + (d.TargetDist >= 1000 ? N(d.TargetDist / 1000, "0.0") + " KM" : N(d.TargetDist) + " M") : d.Speed > 0.3f ? "DRIFT" : "HOLD";
        T(p, what, 450, 368, 26, frame, Align.Center);
        T(p, "LAT " + N(d.Right, "0.0") + "   VERT " + N(d.Up, "0.0") + "   CLOSE " + N(d.Ahead, "0.0"), 450, 402, 20, Line, Align.Center);
        // the right edge
        Arc(842, 46, 9, 0, 360, 3, Blink(t) ? Wh : Dim);
        Frame(836, 100, 864, 126, 3, d.Dampeners ? Line : Dim);
        for (int i = 0; i < 3; i++) Frame(822, 196 + i * 18, 874, 205 + i * 18, 1.5f, i == 1 ? Line : Dim);
        // bottom left and right
        Frame(46, 520, 58, 536, 2, Cy);
        Arc(100, 506, 30, 140, 220, 5, State(d, Fn.Rcs) == 2 ? Line : Dim);
        S(94, 488, 94, 524, 4, Line);
        S(108, 488, 120, 524, 3, Line);
        Arc(158, 512, 30, 200, 270, 5, State(d, Fn.Gyros) == 2 ? Line : Dim);
        Frame(166, 502, 192, 524, 2, Line);
        bool[] q = { d.Dampeners, d.Gear, d.Docked || d.DockReady, d.HasBearing };
        string[] ql = { "D", "G", "C", "T" };
        for (int i = 0; i < 4; i++)
        {
            float x = 700 + (i % 2) * 44, y = 462 + (i / 2) * 38;
            var c = q[i] ? Cy : Dim;
            if (i < 3) Hot(p, x, y, 34, 30, i == 0 ? Fn.Damp : i == 1 ? Fn.Gear : Fn.Connectors);
            Frame(x, y, x + 34, y + 30, q[i] ? 3 : 1.5f, c);
            T(p, ql[i], x + 17, y + 15, 18, q[i] ? Wh : Dim, Align.Center);
        }
        Arc(700, 532, 34, 200, 260, 5, Line);
        S(806, 520, 866, 520, 2, Dim); S(836, 508, 836, 532, 2, Dim); S(866, 508, 866, 532, 2, Dim);
    }

    // ------------------------------------------------------------------ the reticle

    private static void Rings(Pen p, Data d, double t)
    {
        p.Box(14, 14, 886, 566, 3, PlateHi);
        p.Box(40, 32, 750, 452, 3, BlueD);
        for (int i = 0; i < 3; i++) p.Rect(52, 62 + i * 28, 690, 3, BlueD);
        p.Rect(52, 236, 690, 2, BlueD); p.Rect(52, 386, 690, 2, BlueD);
        // speed and acceleration, top right
        T(p, N(d.Speed), 730, 50, 30, Wh, Align.Right);
        T(p, "M/S", 730, 76, 15, Dim, Align.Right);
        T(p, N(d.Accel, "0.0") + " M/S2", 730, 420, 18, Line, Align.Right);

        const float cx = 330, cy = 240;
        float roll = (float)Deg(d.Roll);
        p.Arc(cx, cy, 196, 104 - roll, 256 - roll, 7, Yellow, 6);
        p.Arc(cx, cy, 196, -76 - roll, 76 - roll, 7, Yellow, 6);
        Ring(p, cx, cy, 142, 13, Cy);
        p.Arc(cx, cy, 157, 150 + (float)(t * 25 % 360), 230 + (float)(t * 25 % 360), 6, Blue);
        Ring(p, cx, cy, 102, 8, Line);
        double a = d.Roll + Math.PI / 4;
        for (int i = 0; i < 2; i++)
        {
            float c = (float)Math.Cos(a + i * Math.PI / 2) * 96, s = (float)Math.Sin(a + i * Math.PI / 2) * 96;
            p.Line(cx - c, cy - s, cx + c, cy + s, 8, Line);
        }
        p.Dot(cx, cy, 10, Wh);
        // the marker on the outer arc: toward the target, else the way you're moving across the nose
        float mx = d.HasBearing ? d.Bx : d.Right, my = d.HasBearing ? d.By : -d.Up;
        bool mark = d.HasBearing || mx * mx + my * my > 0.04f;
        double ma = mark ? Math.Atan2(my, mx) : 0.12;
        float dx = cx + 196 * (float)Math.Cos(ma), dy = cy + 196 * (float)Math.Sin(ma);
        p.Dot(dx, dy, 13, mark ? Wh : Dim);
        p.Rect(dx + 18, dy - 4, 54, 8, Yellow);
        p.Rect(cx - 200, cy - 132, 60, 9, Cy);
        T(p, "ROLL " + N(roll), cx - 278, cy - 156, 18, Line);
        if (d.Target != null) T(p, d.Target.Length > 18 ? d.Target.Substring(0, 18) : d.Target, 56, 420, 20, Red);

        // the five keys down the right side
        Fn[] side = { Fn.Antennas, Fn.Weapons, Fn.Sensors, Fn.Lights, Fn.Doors };
        for (int i = 0; i < 5; i++)
        {
            float y = 32 + i * 86;
            int st = State(d, side[i]);
            Hot(p, 776, y, 90, 70, side[i]);
            p.Box(776, y, 866, y + 70, 3, st == 3 ? Red : st == 2 ? Line : PlateHi);
            var c = st == 3 ? Red : st == 2 ? Line : Dim;
            p.Line(800, y + 28, 821, y + 14, 6, c); p.Line(821, y + 14, 842, y + 28, 6, c);
            T(p, Short[(int)side[i]], 821, y + 50, 16, c, Align.Center);
        }
        // the bottom: glyphs, three keys, and the OK box
        Glyphs(p, 34, 512, d);
        string[] keys = { "DAMPENERS", "GEAR", "DOCK" };
        bool[] on = { d.Dampeners, d.Gear, d.Docked };
        for (int i = 0; i < 3; i++)
        {
            float x = 240 + i * 168;
            Hot(p, x, 482, 150, 56, i == 0 ? Fn.Damp : i == 1 ? Fn.Gear : Fn.Connectors);
            p.Box(x, 482, x + 150, 538, 5, on[i] ? Wh : Line);
            if (on[i]) p.Rect(x + 12, 492, 126, 36, Blue);
            T(p, keys[i], x + 75, 510, 20, on[i] ? Wh : i == 2 && d.DockReady && Blink(t) ? Lime : Line, Align.Center);
        }
        bool ok = d.Damaged == 0;
        p.Box(776, 462, 866, 550, 4, ok ? Line : Red);
        T(p, ok ? "OK" : "DMG", 821, 506, 32, ok ? Line : Red, Align.Center);
    }

    // ------------------------------------------------------------------ the green propulsion board

    /// <summary>A key of the board: its top right corner rounded off, a lit lip along the bottom, the name stacked in
    /// short lines. st as State(): 0 none aboard, 1 off or waiting, 2 good, 3 damaged.</summary>
    private static void GreenKey(Pen p, float x, float y, float w, float h, int st, double t, params string[] text)
    {
        var c = st == 3 ? (Blink(t) ? Red : RedD) : st == 2 ? Lime : st == 1 ? Yellow : LimeD;
        const float r = 22;
        p.Line(x, y, x + w - r, y, 4, c);
        p.Arc(x + w - r, y + r, r, -90, 0, 4, c, 15);
        p.Line(x + w, y + r, x + w, y + h, 4, c);
        p.Line(x, y, x, y + h, 4, c);
        p.Rect(x - 2, y + h - 8, w + 4, 9, c);
        var ink = st == 0 ? LimeD : st == 3 ? Red : Line;
        for (int i = 0; i < text.Length; i++) T(p, text[i], x + w / 2, y + (h - 8) / 2 + (i - (text.Length - 1) * 0.5f) * 14, 14, ink, Align.Center);
    }

    private static void Arrow(Pen p, float x, float y, bool right, Color c)
    {
        float k = right ? 1 : -1;
        for (int i = 0; i < 5; i++) p.Line(x + k * i * 3, y - 9 + i * 2, x + k * i * 3, y + 9 - i * 2, 3.5f, c);
    }

    /// <summary>A level ladder: a heading, ticks with figures, and a pointer at the level.</summary>
    private static void Ladder(Pen p, float x, float y, string name, float f)
    {
        T(p, name, x + 36, y + 14, 16, Wh, Align.Center);
        for (int k = 0; k <= 6; k++)
        {
            float ty = y + 34 + k * 13;
            T(p, ((6 - k) * 100 / 6).ToString(C), x + 26, ty, 11, Dim, Align.Right);
            p.Rect(x + 32, ty - 1, k % 3 == 0 ? 14 : 9, 2.5f, Line);
        }
        p.Line(x + 48, y + 34, x + 48, y + 112, 3, Line);
        if (float.IsNaN(f)) { T(p, "--", x + 62, y + 72, 14, Dim, Align.Center); return; }
        float at = y + 112 - 78 * V(f);
        p.Line(x + 50, at, x + 68, at, 5, Wh); p.Line(x + 50, at, x + 56, at - 6, 3, Wh); p.Line(x + 50, at, x + 56, at + 6, 3, Wh);
        T(p, Pc(f), x + 36, y + 124, 14, Lime, Align.Center);
    }

    private static void Systems(Pen p, Data d, double t)
    {
        T(p, "MAIN PROPULSION CONTROLLER", 34, 26, 18, Line);
        // the two ladder boxes
        p.Box(30, 40, 522, 180, 4, Lime); p.Box(532, 40, 746, 180, 4, Lime);
        float rcs = 0;
        for (int i = 1; i < 6; i++) if (i != 3) rcs = Math.Max(rcs, d.Thrust[i]);
        string[] name = { "THR", d.Prop == "WATER" ? "H2O" : d.Prop.Length > 3 ? d.Prop.Substring(0, 3) : d.Prop, "O2", "RCT", "BAT", "LOAD" };
        float[] val = { d.Thr, d.Water, d.O2, d.Reactor, d.Bat, d.Load };
        for (int i = 0; i < 6; i++) Ladder(p, 40 + i * 80, 42, name[i], val[i]);
        Ladder(p, 542, 42, "RCS", rcs); Ladder(p, 608, 42, "CGO", d.Cargo); Ladder(p, 674, 42, "HULL", d.Hull);
        // the segmented blue knob: the drive's thrust round the outside, the power load inside
        p.Dot(822, 112, 60, new Color(10, 44, 66));
        p.Arc(822, 112, 52, -90, -90 + 360 * Math.Max(0.02f, d.Thr), 13, Cy, 9);
        p.Arc(822, 112, 36, 100, 440 - 20, 9, Line, 9);
        p.Arc(822, 112, 36, -90, -90 + 360 * V(d.Load), 9, Blue, 9);
        for (int i = 0; i < 4; i++)
        {
            double a = i * Math.PI / 2 + Math.PI / 2;
            p.Line(822 + 24 * (float)Math.Cos(a), 112 + 24 * (float)Math.Sin(a), 822 + 62 * (float)Math.Cos(a), 112 + 62 * (float)Math.Sin(a), 4, Bg);
        }
        p.Dot(822, 112, 14, Bg);

        // sixteen keys in pairs, each pair joined by arrows, each row on its bus to the side keys
        int full = d.Water > 0.05f ? 2 : float.IsNaN(d.Water) ? 0 : 3;
        int air = d.O2 > 0.05f ? 2 : float.IsNaN(d.O2) ? 0 : 3;
        int[] st =
        {
            full, air, State(d, Fn.Drives), State(d, Fn.Drives) == 2 ? (d.Thr > 0.01f ? 2 : 1) : State(d, Fn.Drives),
            State(d, Fn.Batteries), State(d, Fn.Solar), State(d, Fn.Rcs), State(d, Fn.Gyros),
            State(d, Fn.Vents), State(d, Fn.O2Gen), State(d, Fn.Doors), State(d, Fn.Lights),
            State(d, Fn.Antennas), State(d, Fn.Beacons), State(d, Fn.Laser), State(d, Fn.Sensors),
        };
        string[][] text =
        {
            new[] { "PROPELLANT", "PRESSURE" }, new[] { "OXYGEN", "PRESSURE" }, new[] { "DRIVES", "ENABLED" }, new[] { "ENGINES", "UNDER", "THRUST" },
            new[] { "ELECTRICAL", "BATTERY" }, new[] { "ELECTRICAL", "SOLAR" }, new[] { "AUX RCS", "POWER" }, new[] { "GYRO", "COMMANDS" },
            new[] { "AIR VENT", "CONTROL" }, new[] { "O2", "GENERATOR" }, new[] { "DOOR", "CONTROL" }, new[] { "LIGHTING", "RELAY" },
            new[] { "ANTENNA", "RELAY" }, new[] { "BEACON", "RELAY" }, new[] { "LASER", "LINK" }, new[] { "SENSOR", "ARRAY" },
        };
        float[] col = { 30, 208, 388, 566 };
        Fn[] keys =
        {
            Fn.Tanks, Fn.Count, Fn.Drives, Fn.Drives, Fn.Batteries, Fn.Solar, Fn.Rcs, Fn.Gyros,
            Fn.Vents, Fn.O2Gen, Fn.Doors, Fn.Lights, Fn.Antennas, Fn.Beacons, Fn.Laser, Fn.Sensors,
        };
        for (int i = 0; i < 16; i++) Hot(p, col[i % 4], 198 + i / 4 * 96, 126, 62, keys[i]);
        ScreenUi.Opens(p, col[1], 198, 126, 62, Cat.Oxygen);
        Hot(p, 770, 210, 108, 60, Fn.Reactors);
        Hot(p, 770, 210 + 3 * 96, 108, 60, Fn.Weapons);
        Hot(p, 770, 210 + 96, 108, 60, Fn.Damp);
        Hot(p, 770, 210 + 2 * 96, 108, 60, Fn.Connectors);
        for (int r = 0; r < 4; r++)
        {
            float y = 198 + r * 96;
            var bus = LimeD;
            p.Line(78, y + 78, 756, y + 78, 4, bus);
            p.Line(756, y + 78, 756, y + 40, 4, bus); p.Line(756, y + 40, 770, y + 40, 4, bus);
            for (int i = 0; i < 4; i++)
            {
                p.Line(col[i] + 60, y + 62, col[i] + 60, y + 78, 4, bus);
                GreenKey(p, col[i], y, 126, 62, st[r * 4 + i], t, text[r * 4 + i]);
                if (i % 2 == 1) continue;
                bool both = st[r * 4 + i] == 2 && st[r * 4 + i + 1] == 2;
                var c = both ? Yellow : LimeD;
                p.Line(col[i] + 130, y + 20, col[i] + 160, y + 20, 6, c); Arrow(p, col[i] + 158, y + 20, true, both ? Line : LimeD);
                p.Line(col[i] + 144, y + 42, col[i] + 174, y + 42, 6, c); Arrow(p, col[i] + 146, y + 42, false, both ? Line : LimeD);
            }
        }
        // the interlocks down the side
        int[] side = { State(d, Fn.Reactors), d.Dampeners ? 2 : 1, d.Docked ? 2 : State(d, Fn.Connectors) == 0 ? 0 : State(d, Fn.Connectors) == 3 ? 3 : 1, State(d, Fn.Weapons) };
        string[][] sideText = { new[] { "REACTOR", "ONLINE" }, new[] { "SAFETY", "DAMPENERS" }, new[] { "DOCKING", "CLAMPS" }, new[] { "FIRE", "CONTROL" } };
        for (int i = 0; i < 4; i++) GreenKey(p, 770, 210 + i * 96, 108, 60, side[i], t, sideText[i]);
    }

    // ------------------------------------------------------------------ the scanner station

    // the half-life tables of the console: real isotopes
    private static readonly string[][] Nuclides =
    {
        new[] { "H-3", "12.32 y", "Be-7", "53.2 d", "Be-10", "1.4E6 y", "C-14", "5730 y", "Na-22", "2.6 y", "Na-24", "15 h" },
        new[] { "Al-26", "7.2E5 y", "Mg-28", "20.9 h", "Si-31", "2.6 h", "Si-32", "153 y", "P-32", "14.3 d", "S-35", "87.4 d" },
        new[] { "H-3", "12.32 y", "Be-7", "53.2 d", "Be-10", "1.4E6 y", "C-14", "5730 y", "Na-22", "2.6 y" },
    };

    private static void BigKey(Pen p, float x, float y, float w, string label, int st, bool cream, double t)
    {
        // 0 none, 1 off, 2 on, 3 damaged; a cream key is lit, the rest glow green
        var face = st == 3 ? (Blink(t) ? Red : RedD) : st == 2 && cream ? Cream : st >= 1 ? Green : GreenD;
        p.Box(x, y, x + w, y + 92, 3, st == 0 ? Dim : Line);
        p.Rect(x + 6, y + 6, w - 12, 80, face);
        p.Rect(x + 8, y + 9, 14, 5, Wh);
        var ink = face == Cream ? new Color(120, 120, 104) : st == 0 ? Dim : Wh;
        T(p, label, x + w / 2, y + 50, 30, ink, Align.Center);
        T(p, st == 3 ? "FAULT" : st == 0 ? "NONE" : st == 2 ? "ACTIVE" : "STANDBY", x + w / 2, y + 24, 12, ink, Align.Center);
    }

    private static void Scan(Pen p, Data d, double t)
    {
        T(p, "ACTIVE SCANNERS - THERMAL STATION REGULATION", 90, 24, 18, Line);
        // top row: what's emitting now (cream); bottom row: the stations behind them
        string[] top = { "COM", "FUS", "SPL", "RDL", "LAN" };
        Fn[] tf = { Fn.Antennas, Fn.Drives, Fn.Solar, Fn.Sensors, Fn.Laser };
        bool[] hot = { State(d, Fn.Antennas) == 2, d.Thr > 0.01f, State(d, Fn.Solar) == 2, State(d, Fn.Sensors) == 2, State(d, Fn.Laser) == 2 };
        for (int i = 0; i < 5; i++) { Hot(p, 90 + i * 140, 44, 108, 92, tf[i]); BigKey(p, 90 + i * 140, 44, 108, top[i], State(d, tf[i]), hot[i], t); }
        string[] low = { "COM", "FUS", "SPL", "RDL", "LAN", "COM" };
        Fn[] lf = { Fn.Beacons, Fn.Reactors, Fn.Batteries, Fn.Weapons, Fn.Connectors, Fn.Lights };
        bool[] lhot = { false, false, d.BatFlow < -0.001f, d.HasBearing, d.Docked, false };
        for (int i = 0; i < 6; i++) { Hot(p, 34 + i * 142, 146, 112, 92, lf[i]); BigKey(p, 34 + i * 142, 146, 112, low[i], State(d, lf[i]), lhot[i], t); }
        p.Rect(26, 256, 848, 8, Line);

        // the tables
        for (int g = 0; g < 3; g++)
        {
            float x = 30 + g * 152;
            T(p, "NUCLIDE", x + 34, 284, 13, Line, Align.Center); T(p, "HALF LIFE", x + 106, 284, 13, Line, Align.Center);
            for (int s = 0; s < 3; s++)
            {
                float y = 298 + s * 92;
                p.Line(x, y, x, y + 84, 3, Line); p.Line(x, y, x + 62, y, 3, Line);
                p.Line(x + 74, y, x + 74, y + 84, 3, Line); p.Line(x + 74, y, x + 140, y, 3, Line); p.Line(x + 140, y, x + 140, y + 12, 3, Line);
                var tab = Nuclides[s];
                int rows = tab.Length / 2;
                for (int r = 0; r < rows; r++)
                {
                    T(p, tab[r * 2], x + 10, y + 12 + r * 13.4f, 12, Line);
                    T(p, tab[r * 2 + 1], x + 132, y + 12 + r * 13.4f, 12, Line, Align.Right);
                }
            }
        }
        p.Line(30, 576, 30, 586, 3, Line); p.Line(30, 586, 474, 586, 3, Line); p.Line(474, 576, 474, 586, 3, Line);

        // sixteen notched keys; a damaged function turns its key red
        Fn[] grid = { Fn.Drives, Fn.Rcs, Fn.Gyros, Fn.Damp, Fn.Reactors, Fn.Batteries, Fn.Solar, Fn.Tanks, Fn.O2Gen, Fn.Vents, Fn.Doors, Fn.Cargo, Fn.Antennas, Fn.Airlocks, Fn.Weapons, Fn.Connectors };
        for (int i = 0; i < 16; i++)
        {
            float x = 492 + (i % 4) * 97, y = 282 + (i / 4) * 66;
            int st = State(d, grid[i]);
            Hot(p, x, y, 92, 60, grid[i]);
            if (st == 3) p.Rect(x + 3, y + 3, 86, 54, Blink(t) ? Red : RedD);
            var c = st == 0 ? Dim : Line;
            // the top right corner is cut
            p.Line(x, y, x + 70, y, 4, c); p.Line(x + 70, y, x + 92, y + 18, 4, c); p.Line(x + 92, y + 18, x + 92, y + 60, 4, c);
            p.Line(x + 92, y + 60, x, y + 60, 4, c); p.Line(x, y + 60, x, y, 4, c);
            T(p, Short[(int)grid[i]], x + 46, y + 22, 18, c, Align.Center);
            var l = d.Fns[(int)grid[i]];
            T(p, st == 0 ? "--" : l.On + "/" + l.Count, x + 46, y + 39, 13, c, Align.Center);
            p.Rect(x + 28, y + 49, 36, 6, st == 2 ? Wh : st == 1 ? CreamD : PlateHi);
        }
        // four counters and the little sliders
        string[] names = { "SPEED M/S", "LOAD %", d.Prop + " %", "BATT %" };
        string[] vals = { Num(d.Speed), Num(V(d.Load) * 100), float.IsNaN(d.Water) ? "---" : Num(d.Water * 100), float.IsNaN(d.Bat) ? "---" : Num(d.Bat * 100) };
        for (int i = 0; i < 4; i++)
        {
            float x = 492 + i * 82;
            T(p, names[i], x + 36, 564, 12, Line, Align.Center);
            p.Box(x, 578, x + 72, 628, 3, Line);
            p.Rect(x + 6, 583, 60, 26, BlueD);
            T(p, vals[i], x + 36, 596, 24, Wh, Align.Center);
            p.Line(x + 10, 618, x + 62, 618, 3, Dim); p.Rect(x + 8 + 52 * Math.Min(1, (i == 0 ? d.Speed / 100 : i == 1 ? V(d.Load) : i == 2 ? V(d.Water) : V(d.Bat))), 613, 4, 10, Wh);
        }
        float[] knob = { d.Thr, V(d.Load), V(d.Hull) };
        for (int i = 0; i < 3; i++)
        {
            float y = 590 + i * 17;
            p.Line(828, y, 880, y, 7, PlateHi);
            p.Dot(828 + 52 * V(knob[i]), y, 7, Wh);
        }
    }

    private static string Num(double v) => Math.Max(0, Math.Min(999, Math.Round(v))).ToString("000", C);

    // ------------------------------------------------------------------ the reserve columns

    /// <summary>A key of the reserve screen: rounded on the right, the name in it and a lamp tab along the bottom.</summary>
    private static void TabKey(Pen p, Data d, float x, float y, Fn f, double t)
    {
        const float w = 140, h = 96, r = 22;
        int st = State(d, f);
        Hot(p, x, y, w, h, f);
        var c = st == 3 ? (Blink(t) ? Red : RedD) : st == 0 ? Dim : Line;
        p.Line(x, y, x + w - 10, y, 7, c);
        p.Arc(x + w - 10, y + 10, 10, -90, 0, 7, c, 18);
        p.Line(x + w, y + 10, x + w, y + h - r, 7, c);
        p.Arc(x + w - r, y + h - r, r, 0, 90, 7, c, 15);
        p.Line(x + w - r, y + h, x, y + h, 7, c);
        p.Line(x, y + h, x, y, 7, c);
        var l = d.Fns[(int)f];
        T(p, Short[(int)f], x + w / 2, y + 32, 26, st == 0 ? Dim : Wh, Align.Center);
        T(p, st == 0 ? "NONE" : st == 3 ? "FAULT" : l.On + " / " + l.Count, x + w / 2, y + 58, 19, c, Align.Center);
        p.Rect(x + w * 0.26f, y + h - 17, w * 0.48f, 13, st == 2 ? Cream : st == 3 ? c : st == 1 ? CreamD : PlateHi);
    }

    private static void Reserves(Pen p, Data d, double t)
    {
        // eight keys down the left, four down the right beside the lower ones
        Fn[] left = { Fn.Drives, Fn.Rcs, Fn.Gyros, Fn.Reactors, Fn.Batteries, Fn.Solar, Fn.Tanks, Fn.O2Gen };
        for (int i = 0; i < 8; i++) TabKey(p, d, 24, 30 + i * 114, left[i], t);
        Fn[] right = { Fn.Antennas, Fn.Connectors, Fn.Doors, Fn.Weapons };
        for (int i = 0; i < 4; i++) TabKey(p, d, 476, 30 + (i + 4) * 114, right[i], t);

        // the three columns: propellant, oxygen and battery, cream from the bottom and fading at the level
        string[] head = { d.Prop.Length > 5 ? d.Prop.Substring(0, 5) : d.Prop, "O2", "BATT" };
        float[] level = { d.Water, d.O2, d.Bat };
        const int cells = 22;
        for (int k = 0; k < 3; k++)
        {
            float x = 188 + k * 90, v = V(level[k]);
            T(p, head[k], x + 42, 28, 22, Wh, Align.Center);
            T(p, Pc(level[k]), x + 42, 52, 19, Line, Align.Center);
            int lit = (int)Math.Ceiling(v * cells - 0.01f);
            bool low = !float.IsNaN(level[k]) && v < 0.15f;
            for (int i = 0; i < cells; i++)
            {
                float y = 932 - (i + 1) * 39;
                Color c = new Color(14, 36, 66);
                if (i < lit)
                {
                    // the top few lit cells fade into the glass
                    float fade = MathHelper.Clamp((i - (lit - 6)) / 6f, 0, 1);
                    c = Color.Lerp(low ? Red : Cream, low ? RedD : new Color(96, 112, 132), fade);
                }
                p.Rect(x + 6, y + 4, 72, 31, c);
                p.Box(x + 3, y + 1, x + 81, y + 38, 3, i < lit ? Wh : Line);
            }
            p.Box(x - 1, 70, x + 85, 936, 4, Line);
        }
        T(p, "RESERVES", 470, 82, 26, Wh);
        p.Rect(462, 100, 148, 8, Line);

        // the round dial: the power load and the thrust as arcs, split by a crosshair
        const float cx = 548, cy = 270;
        p.Dot(cx, cy, 85, new Color(8, 30, 62));
        Ring(p, cx, cy, 75, 18, new Color(36, 104, 196));
        for (int i = 0; i < 60; i++)
        {
            double a = i * Math.PI / 30;
            p.Line(cx + 67 * (float)Math.Cos(a), cy + 67 * (float)Math.Sin(a), cx + 83 * (float)Math.Cos(a), cy + 83 * (float)Math.Sin(a), 2, new Color(14, 50, 104));
        }
        p.Dot(cx, cy, 66, new Color(8, 30, 62));
        Ring(p, cx, cy, 51, 18, BlueD);
        p.Arc(cx, cy, 51, -180, -180 + 180 * V(d.Load), 18, Cy, 6);
        p.Arc(cx, cy, 51, 0, 180 * Math.Max(0.03f, d.Thr), 18, Cy, 6);
        Ring(p, cx, cy, 61, 5, Line);
        Ring(p, cx, cy, 39, 7, Line);
        p.Line(cx - 82, cy, cx - 36, cy, 10, Line); p.Line(cx + 36, cy, cx + 82, cy, 10, Line);
        p.Line(cx, cy + 38, cx, cy + 85, 10, Line);
        p.Dot(cx, cy, 28, Bg);
        T(p, Pc(d.Load), cx, cy, 30, Wh, Align.Center);
        T(p, "LOAD " + N(d.LoadMW, "0.0") + " MW", cx, 412, 17, Line, Align.Center);
        T(p, "THRUST " + Pc(d.Thr) + "%", cx, 436, 17, Line, Align.Center);
    }

    // ------------------------------------------------------------------ the whole console

    /// <summary>A screen fitted into a place on the console, in its own pen, on its own dark glass.</summary>
    private static void Place(Pen console, Data d, int which, float x, float y, float w, float h, double t)
    {
        console.Rect(x - 10, y - 10, w + 20, h + 20, Bg);
        console.Box(x - 10, y - 10, x + w + 10, y + h + 10, 4, PlateHi);
        var size = Size(which);
        float k = Math.Min(w / size.X, h / size.Y);
        var pen = new Pen
        {
            P = console.P, K = console.K * k, MaxY = size.Y,
            X = console.X + (x + (w - size.X * k) / 2) * console.K, Y = console.Y + (y + (h - size.Y * k) / 2) * console.K,
        };
        Screen(pen, d, which, t);
    }

    private static void Screw(Pen p, float x, float y) { p.Dot(x, y, 7, Metal); p.Line(x - 4, y - 4, x + 4, y + 4, 2, Bg); }

    private static void Console(Pen p, Data d, double t)
    {
        var shell = new Color(46, 60, 66);
        p.Rect(0, 0, 1080, 1390, shell);
        // overhead banks
        Place(p, d, OverheadL, 20, 20, 470, 324, t);
        Place(p, d, OverheadR, 590, 20, 470, 324, t);
        // the upper screens with the speaker plate between them
        Place(p, d, ThrustCtl, 30, 380, 410, 273, t);
        Place(p, d, Telemetry, 640, 380, 410, 273, t);
        p.Rect(470, 384, 140, 268, Plate);
        p.Box(486, 400, 594, 560, 3, PlateHi);
        for (int i = 0; i < 5; i++)
            for (int k = 0; k < 4; k++) p.Dot(510 + k * 20, 428 + i * 26, 5, Bg);
        T(p, "R0-053", 540, 610, 24, Dim, Align.Center);
        // the box and the reticle with the switch strips between them
        Place(p, d, Docking, 50, 700, 380, 245, t);
        Place(p, d, Reticle, 650, 700, 380, 245, t);
        Fn[] sw = { Fn.Drives, Fn.Rcs, Fn.Gyros, Fn.Reactors, Fn.Batteries, Fn.Solar, Fn.Antennas, Fn.Lights, Fn.Doors };
        for (int c = 0; c < 3; c++)
        {
            float x = 472 + c * 50;
            p.Rect(x - 18, 706, 36, 248, Plate);
            Screw(p, x - 9, 716); Screw(p, x + 9, 716);
            for (int r = 0; r < 3; r++)
            {
                float y = 772 + r * 62;
                var f = sw[c * 3 + r];
                int st = State(d, f);
                Hot(p, x - 18, y - 34, 36, 64, f);
                p.Line(x, y + (st >= 2 ? -16 : 16), x, y, 6, Metal);
                p.Dot(x, y, 13, Bg); p.Dot(x, y + (st >= 2 ? -16 : 16), 8, st == 3 ? Red : Metal);
                p.Dot(x, y + 26, 4, st == 2 ? Lime : st == 3 ? Red : LimeD);
                T(p, Short[(int)f], x, y - 28, 9, Line, Align.Center);
            }
        }
        // the bottom deck: systems board, the "systems control" plate, scanner station
        Place(p, d, Board, 30, 1000, 400, 267, t);
        Place(p, d, Scanner, 650, 1000, 400, 285, t);
        T(p, "SYSTEMS CONTROL", 540, 1004, 20, Line, Align.Center);
        p.Box(478, 1022, 602, 1110, 3, Dim);
        T(p, "SYS " + (d.Damaged == 0 ? "NOMINAL" : "FAULT"), 540, 1040, 14, d.Damaged == 0 ? Line : Red, Align.Center);
        for (int i = 0; i < 4; i++)
        {
            float x = 497 + i * 29;
            p.Line(x, 1056, x, 1088, 3, Dim);
            float f = i == 0 ? V(d.Load) : i == 1 ? V(d.Bat) : i == 2 ? V(d.Water) : V(d.O2);
            p.Rect(x - 7, 1086 - 30 * f, 14, 5, Wh);
        }
        T(p, "LOAD BAT H2O O2", 540, 1100, 11, Dim, Align.Center);
        for (int r = 0; r < 2; r++)
        {
            float y = 1126 + r * 76;
            p.Box(474, y, 606, y + 62, 4, Metal);
            for (int i = 0; i < 4; i++) { p.Dot(495 + i * 30, y + 31, 10, Bg); p.Dot(495 + i * 30, y + 31 + (Noise(r * 4 + i, 0) > 0.5f ? 4 : -4), 6, Metal); }
        }
        Screw(p, 18, 362); Screw(p, 1062, 362); Screw(p, 18, 680); Screw(p, 1062, 680); Screw(p, 18, 975); Screw(p, 1062, 975);
        // the lip below, with the ship's name
        p.Rect(0, 1310, 1080, 80, Plate);
        p.Rect(0, 1310, 1080, 6, PlateHi);
        T(p, d.Ship.ToUpperInvariant(), 540, 1350, 34, Dim, Align.Center);
    }
}
