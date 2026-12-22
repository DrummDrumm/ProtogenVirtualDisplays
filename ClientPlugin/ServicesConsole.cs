using System;
using System.Collections.Generic;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The ship-services wall panel, after the yellow-on-navy board in the show's galley: pills for the rooms' air and the
/// doors, fill squares for oxygen, water and stored power, up/down arrows for what is filling and draining, module
/// buttons for generators, vents, gravity and medical; a bracketed list of the services with bars; dials for seals,
/// doors and docking; cards for the tanks with a little history graph each; and the ship's name large in a dark pane.
/// The reading is in ServicesRead.cs; this file draws only, so the preview can run it.
/// </summary>
internal static partial class Services
{
    internal sealed class Svc { public string Label = "", Val = ""; public float V = float.NaN; public int State; }

    internal sealed class Tank
    {
        public string Code = "", Name = "", Status = "", Cap = "";
        public float Fill;
        /// <summary>1 filling, -1 draining, 0 steady; 3 damaged or off.</summary>
        public int State;
        public readonly List<float> Hist = new List<float>();
    }

    internal sealed class Data
    {
        public double ReadAt = -100, ListsAt = -100, HistAt = -100;
        public string Ship = "";
        /// <summary>Per vent: 1 sealed and holding air, 2 thin air, 3 leaking or can't seal, 0 off.</summary>
        public readonly List<int> Vents = new List<int>();
        /// <summary>Per door (airlocks are counted apart): 1 closed, 2 moving, 3 open, 0 off.</summary>
        public readonly List<int> Doors = new List<int>();
        /// <summary>The second gas after oxygen: WATER / H2O, or HYDROGEN / H2 on a ship with hydrogen tanks and no water.</summary>
        public string Gas2 = "WATER", Gas2Short = "H2O";
        public float O2 = float.NaN, Water = float.NaN, Pwr = float.NaN, Air = float.NaN, Ice = float.NaN, Cargo = float.NaN;
        /// <summary>Trends for O2, water, battery, room air, ice, cargo: 1 rising, -1 falling, 0 steady.</summary>
        public readonly int[] Trend = new int[6];
        public int Gens, GensOn, VentCount, VentsSealed, Grav, GravOn, Med, MedOn, DoorCount, DoorsClosed, AirlockCount, AirlocksClosed, Docks, DocksLocked, Lights, LightsOn;
        public readonly List<Svc> List = new List<Svc>();
        public readonly List<Tank> Tanks = new List<Tank>();
        public int Leaks;
        /// <summary>The rooms (one per vent): name, air 0-1, state as for Vents.</summary>
        public readonly List<(string Name, float Air, int State)> Rooms = new List<(string, float, int)>();
        /// <summary>The doors by name, state as for Doors.</summary>
        public readonly List<(string Name, int State)> DoorList = new List<(string, int)>();
        /// <summary>The airlocks (SDX2's airlock blocks) by name, state as for Doors.</summary>
        public readonly List<(string Name, int State)> AirlockList = new List<(string, int)>();
        /// <summary>Every block that needs attention, worst first: state 2 caution, 3 bad.</summary>
        public readonly List<(string Name, string Problem, float V, int State)> Needs = new List<(string, string, float, int)>();
        public int TankCount;
    }

    private static readonly Color Bg = new Color(4, 7, 12), Panel = new Color(14, 30, 48), PanelD = new Color(9, 19, 32), Edge = new Color(52, 82, 110),
        Yel = new Color(226, 232, 64), YelD = new Color(84, 90, 34), Lime = new Color(170, 226, 72), Cy = new Color(70, 198, 232), CyD = new Color(22, 70, 92),
        Wh = new Color(232, 240, 246), Txt = new Color(200, 222, 236), TxtD = new Color(92, 118, 140), Red = new Color(236, 72, 72), Amb = new Color(240, 170, 60),
        Name = new Color(6, 10, 16);

    private static void T(Pen p, string s, float x, float y, float sz, Color c, Align a = Align.Left, bool mono = true)
    {
        if (!string.IsNullOrEmpty(s)) p.Text(s, x, y - sz * 0.6f, sz * 1.2f, c, a, mono);
    }

    private static string Clip(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : s.Substring(0, n - 1) + ".";
    public static string Pct(float v) => float.IsNaN(v) ? "--" : ((int)Math.Round(v * 100)).ToString(C) + "%";
    private static Color Tone(int s) => s == 3 ? Red : s == 2 ? Amb : s == 1 ? Lime : YelD;

    /// <summary>The 1700 x 500 design into W x H (letterboxed).</summary>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        const float dw = 1700, dh = 500;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        Board(pen, d, t);
    }

    private static void Board(Pen p, Data d, double t)
    {
        // the slab with a lit lower lip
        p.Rect(6, 6, 1688, 488, Panel);
        p.Rect(6, 6, 1688, 3, Edge);
        p.Rect(6, 484, 1688, 10, new Color(120, 200, 230));
        p.Rect(6, 480, 1688, 4, CyD);
        bool blink = ((int)(t * 2)) % 2 == 0;

        Left(p, d, t, blink);
        Middle(p, d);
        Dials(p, d);
        Cards(p, d);
        NamePane(p, d, blink);
        AttentionList(p, d, blink);
    }

    /// <summary>The list at the right end: the blocks that need attention, worst first.</summary>
    private static void AttentionList(Pen p, Data d, bool blink)
    {
        float x0 = 1496, y0 = 50, x1 = 1680;
        p.Rect(x0, y0, x1 - x0, 16, Yel);
        T(p, d.Needs.Count == 0 ? "ATTENTION" : "ATTENTION  " + d.Needs.Count, x0 + 8, y0 + 8, 7, Name);
        int n = Math.Min(14, d.Needs.Count);
        if (n == 0) T(p, "ALL OK", (x0 + x1) / 2, 140, 12, Lime, Align.Center);
        ScreenUi.Opens(p, x0, y0, x1 - x0, 16, Cat.Damaged);
        int top = ScreenUi.Scroll(p, "needs", x0, y0, x1, 470, d.Needs.Count, n);
        for (int i = 0; i < n; i++)
        {
            var r = d.Needs[top + i];
            float y = y0 + 34 + i * 28;
            var c = r.State == 3 ? (blink ? Red : Mix(Red, Panel, 0.5f)) : Amb;
            p.Rect(x0, y - 9, 6, 18, c);
            T(p, Clip(r.Name.ToUpperInvariant(), Math.Max(6, 24 - r.Problem.Length)), x0 + 12, y - 2, 6, Txt);
            T(p, r.Problem, x1, y - 2, 6, c, Align.Right);
            if (!float.IsNaN(r.V)) p.Rect(x0 + 12, y + 8, (x1 - x0 - 12) * MathHelper.Clamp(r.V, 0, 1), 2, Mix(c, Panel, 0.3f));
        }
        if (d.Needs.Count > top + n) T(p, "+" + (d.Needs.Count - top - n) + " MORE", x1, 462, 6, TxtD, Align.Right);
    }

    // ------------------------------------------------------------------ left: pills, squares, arrows, modules

    private static void Left(Pen p, Data d, double t, bool blink)
    {
        // the frame
        p.Box(24, 40, 370, 470, 2, Yel);
        p.Rect(24, 40, 70, 4, Yel);
        // the room-air slider down the left
        float sx = 46, sy0 = 160, sy1 = 450;
        p.Box(sx - 10, sy0, sx + 10, sy1, 1.5f, Yel);
        float air = float.IsNaN(d.Air) ? 0 : MathHelper.Clamp(d.Air, 0, 1);
        p.Rect(sx - 6, sy1 - 4 - (sy1 - sy0 - 8) * air, 12, (sy1 - sy0 - 8) * air, d.Air < 0.5f ? Red : Lime);
        T(p, "AIR", sx, sy0 - 12, 7, Txt, Align.Center);
        // two columns of pills: vents, doors
        T(p, "VENT", 92, 54, 7, TxtD, Align.Center);
        T(p, "DOOR", 140, 54, 7, TxtD, Align.Center);
        int vt = ScreenUi.Scroll(p, "vents", 70, 46, 115, 274, d.Vents.Count, 9), dt = ScreenUi.Scroll(p, "doors", 117, 46, 162, 274, d.Doors.Count, 9);
        for (int i = 0; i < 9; i++)
        {
            float y = 72 + i * 21;
            // a pill per vent and door the ship has, no empty ones under them
            if (vt + i < d.Vents.Count) Pill(p, 92, y, d.Vents[vt + i], blink);
            if (dt + i < d.Doors.Count) Pill(p, 140, y, d.Doors[dt + i], blink);
        }
        if (d.Vents.Count > vt + 9) T(p, "+" + (d.Vents.Count - vt - 9), 92, 268, 6, TxtD, Align.Center);
        if (d.Doors.Count > dt + 9) T(p, "+" + (d.Doors.Count - dt - 9), 140, 268, 6, TxtD, Align.Center);
        // the three fill squares
        var sq = new (string L, float V, bool Low)[] { ("O2", d.O2, d.O2 < 0.2f), (d.Gas2Short, d.Water, d.Water < 0.1f), ("PWR", d.Pwr, d.Pwr < 0.15f) };
        for (int i = 0; i < 3; i++)
        {
            float x = 196, y = 64 + i * 64;
            var s = sq[i];
            p.Rect(x, y, 58, 46, YelD);
            float v = float.IsNaN(s.V) ? 0 : MathHelper.Clamp(s.V, 0, 1);
            p.Rect(x, y + 46 * (1 - v), 58, 46 * v, s.Low ? Red : Lime);
            p.Box(x, y, x + 58, y + 46, 1.5f, Yel);
            T(p, s.L, x + 64, y + 14, 7, Txt);
            T(p, Pct(s.V), x + 64, y + 32, 7, s.Low ? Red : Yel);
        }
        // the arrows: what is filling and what is draining
        var tl = new[] { "O2", d.Gas2Short, "BAT", "AIR", "ICE", "CRGO" };
        for (int i = 0; i < 6; i++)
        {
            float x = 74 + (i % 3) * 46, y = i < 3 ? 296 : 392;
            int tr = d.Trend[i];
            Tri(p, x, y, 26, 22, 0, tr > 0 ? Lime : YelD);
            p.Rect(x - 18, y + 16, 36, 2, Yel);
            Tri(p, x, y + 34, 26, 22, MathHelper.Pi, tr < 0 ? Amb : YelD);
            T(p, tl[i], x, y + 60, 6, TxtD, Align.Center);
        }
        // the module buttons
        var mods = new (string L, int On, int N)[] { ("GEN", d.GensOn, d.Gens), ("VENT", d.VentsSealed, d.VentCount), ("GRAV", d.GravOn, d.Grav), ("MED", d.MedOn, d.Med) };
        var lists = new Cat?[] { Cat.Generators, Cat.Vents, Cat.Gravity, Cat.Medical };
        for (int i = 0; i < 4; i++)
        {
            float x = 236, y = 282 + i * 46;
            ScreenUi.Opens(p, x, y, 120, 30, lists[i]);
            var m = mods[i];
            bool lit = m.On > 0;
            p.Rect(x, y, 120, 30, lit ? Mix(Yel, Panel, 0.75f) : PanelD);
            p.Box(x, y, x + 120, y + 30, 1.5f, lit ? Yel : YelD);
            T(p, m.L, x + 10, y + 15, 7, lit ? Yel : TxtD);
            T(p, m.N == 0 ? "--" : m.On + "/" + m.N, x + 110, y + 15, 7, lit ? Txt : TxtD, Align.Right);
        }
    }

    /// <summary>A rounded pill lamp: -1 empty slot, 0 off, 1 green, 2 amber, 3 red (blinking).</summary>
    private static void Pill(Pen p, float x, float y, int s, bool blink)
    {
        Color edge = s < 0 ? YelD : Yel;
        Color fill = s == 1 ? Lime : s == 2 ? Amb : s == 3 ? (blink ? Red : Mix(Red, Panel, 0.6f)) : PanelD;
        p.Dot(x - 12, y, 7, edge); p.Dot(x + 12, y, 7, edge); p.Rect(x - 12, y - 7, 24, 14, edge);
        p.Dot(x - 12, y, 5.5f, fill); p.Dot(x + 12, y, 5.5f, fill); p.Rect(x - 12, y - 5.5f, 24, 11, fill);
    }

    private static void Tri(Pen p, float x, float y, float w, float h, float rot, Color c) => p.P.Tri(p.X + x * p.K, p.Y + y * p.K, w * p.K, h * p.K, rot, c);

    // ------------------------------------------------------------------ middle: the services list in its bracket

    private static void Middle(Pen p, Data d)
    {
        float x0 = 400, y0 = 64, x1 = 760, y1 = 446;
        // the tab above, and the bracket with clipped corners
        p.Rect(470, 28, 120, 18, Lime);
        T(p, "SERVICES", 530, 37, 7, Name, Align.Center);
        float c = 26;
        p.Line(x0 + c, y0, x1, y0, 2.5f, Yel);
        p.Line(x0, y0 + c, x0 + c, y0, 2.5f, Yel);
        p.Line(x0, y0 + c, x0, y1 - c, 2.5f, Yel);
        p.Line(x0, y1 - c, x0 + c, y1, 2.5f, Yel);
        p.Line(x0 + c, y1, x1, y1, 2.5f, Yel);
        p.Line(x1, y0, x1, y0 + 40, 2.5f, Yel);
        p.Line(x1, y1 - 40, x1, y1, 2.5f, Yel);
        // the two side tabs
        foreach (var ty in new[] { 140f, 260f })
        {
            p.Line(x0 + 18, ty, x0 + 30, ty - 16, 1.5f, Lime); p.Line(x0 + 30, ty - 16, x0 + 30, ty + 50, 1.5f, Lime);
            p.Line(x0 + 18, ty, x0 + 18, ty + 66, 1.5f, Lime); p.Line(x0 + 18, ty + 66, x0 + 30, ty + 50, 1.5f, Lime);
        }
        int n = Math.Min(8, d.List.Count);
        float rh = (y1 - y0 - 30) / 8f;
        for (int i = 0; i < n; i++)
        {
            var s = d.List[i];
            float ry = y0 + 18 + i * rh, rx = x0 + 50, rw = x1 - x0 - 110;
            p.Rect(rx, ry, rw, rh - 8, Mix(Cy, Panel, i % 2 == 0 ? 0.55f : 0.68f));
            T(p, s.Label, rx + 10, ry + 11, 7, Wh);
            float v = float.IsNaN(s.V) ? 0 : MathHelper.Clamp(s.V, 0, 1);
            p.Rect(rx + 10, ry + rh - 18, (rw - 20), 4, CyD);
            p.Rect(rx + 10, ry + rh - 18, (rw - 20) * v, 4, s.State == 3 ? Red : s.State == 2 ? Amb : Wh);
            // the value pill at the end
            float px = x1 - 50;
            p.Rect(px, ry + 6, 40, rh - 20, s.State == 3 ? Red : s.State == 2 ? Amb : Mix(Cy, Wh, 0.4f));
            T(p, s.Val, px + 20, ry + 6 + (rh - 20) / 2, 6, Name, Align.Center);
        }
    }

    // ------------------------------------------------------------------ the dials and chips

    private static void Dials(Pen p, Data d)
    {
        float x0 = 780, y0 = 64, x1 = 930;
        p.Box(x0, y0, x1, 446, 2, Yel);
        p.Rect(x0 + 10, y0 + 10, x1 - x0 - 20, 14, Lime);
        T(p, "STATUS", (x0 + x1) / 2, y0 + 17, 6, Name, Align.Center);
        var dl = new (string L, int On, int N)[] { ("SEAL", d.VentsSealed, d.VentCount), ("DOOR", d.DoorsClosed, d.DoorCount), ("DOCK", d.DocksLocked, d.Docks), ("GEN", d.GensOn, d.Gens), ("GRAV", d.GravOn, d.Grav), ("MED", d.MedOn, d.Med) };
        var lists = new Cat?[] { Cat.Vents, Cat.Doors, Cat.Dock, Cat.Generators, Cat.Gravity, Cat.Medical };
        for (int i = 0; i < 6; i++)
        {
            float cx = x0 + 42 + (i % 2) * 66, cy = y0 + 62 + (i / 2) * 76;
            ScreenUi.Opens(p, cx - 24, cy - 24, 48, 62, lists[i]);
            var m = dl[i];
            float f = m.N > 0 ? (float)m.On / m.N : 0;
            p.Dot(cx, cy, 22, Mix(Wh, Panel, 0.85f));
            // the pie: wedges stepped round from the top
            if (f > 0) for (float rr = 3; rr <= 18; rr += 3) p.Arc(cx, cy, rr, -90, -90 + 360 * f, 3.6f, m.On < m.N && i < 2 ? Amb : Wh, 6);
            p.Arc(cx, cy, 22, 0, 360, 2, Yel, 12);
            T(p, m.L + " " + (m.N == 0 ? "-" : m.On + "/" + m.N), cx, cy + 32, 5.5f, Txt, Align.Center);
        }
        // chips: lights, ice, cargo
        var chips = new (string L, float V)[] { ("LIGHT", d.Lights > 0 ? (float)d.LightsOn / d.Lights : float.NaN), ("ICE", d.Ice), ("CARGO", d.Cargo) };
        for (int i = 0; i < 3; i++)
        {
            float y = 316 + i * 42, x = x0 + 76;
            T(p, chips[i].L, x0 + 12, y + 10, 6, TxtD);
            p.Rect(x, y, 58, 20, YelD);
            float v = float.IsNaN(chips[i].V) ? 0 : MathHelper.Clamp(chips[i].V, 0, 1);
            p.Rect(x, y, 58 * v, 20, Lime);
            T(p, Pct(chips[i].V), x0 + 12, y + 24, 6, Txt);
        }
    }

    // ------------------------------------------------------------------ the tank cards

    private static void Cards(Pen p, Data d)
    {
        float x0 = 946, y0 = 64, x1 = 1110;
        p.Line(x0, y0, x1, y0, 2, Yel);
        p.Line(x1, y0, x1, 446, 2, Yel);
        p.Line(x0, 446, x1, 446, 2, Yel);
        int n = Math.Min(4, d.Tanks.Count);
        if (n == 0) T(p, "NO TANKS", (x0 + x1) / 2, 250, 8, TxtD, Align.Center);
        int top = ScreenUi.Scroll(p, "tanks", x0, y0, x1, 446, d.Tanks.Count, n);
        for (int i = 0; i < n; i++)
        {
            var tk = d.Tanks[top + i];
            float y = y0 + 14 + i * 94;
            // the graph thumbnail: a light card with cyan history bars
            p.Rect(x0 + 4, y, 44, 72, Mix(Wh, Panel, 0.15f));
            int hn = tk.Hist.Count;
            for (int j = 0; j < 10; j++)
            {
                float v = j < hn ? tk.Hist[hn - Math.Min(hn, 10) + Math.Min(j, hn - 1)] : 0;
                if (j >= hn) break;
                float bh = 60 * MathHelper.Clamp(v, 0, 1);
                p.Rect(x0 + 8 + j * 4, y + 66 - bh, 3, bh, Cy);
            }
            var tc = tk.State == 3 ? Red : tk.State == 1 ? Lime : tk.State == -1 ? Amb : Wh;
            T(p, tk.Code, x0 + 56, y + 10, 10, tc);
            T(p, "CONTENT " + Pct(tk.Fill), x0 + 56, y + 30, 6, Txt);
            T(p, "STATUS " + tk.Status, x0 + 56, y + 44, 6, Txt);
            T(p, "CAP " + tk.Cap, x0 + 56, y + 58, 6, Txt);
        }
        if (d.Tanks.Count > top + n) T(p, "+" + (d.Tanks.Count - top - n) + " MORE", x1 - 8, 438, 6, TxtD, Align.Right);
        // the boxes and dots along the bottom of the left part
        var bxs = new[] { "V" + d.VentCount, "D" + d.DoorCount, "A" + d.AirlockCount, "T" + d.TankCount, "G" + d.Gens, "L" + d.Lights, "M" + d.Med };
        var boxes = new Cat?[] { Cat.Vents, Cat.Doors, Cat.Airlocks, d.Gas2 == "WATER" ? Cat.Water : Cat.Hydrogen, Cat.Generators, Cat.Lights, Cat.Medical };
        for (int i = 0; i < bxs.Length; i++)
        {
            float bx = 440 + i * 54;
            ScreenUi.Opens(p, bx, 456, 46, 20, boxes[i]);
            p.Box(bx, 456, bx + 46, 476, 1.5f, Yel);
            T(p, bxs[i], bx + 23, 466, 6, Txt, Align.Center);
        }
        p.Dot(830, 466, 9, d.Leaks > 0 ? Red : Yel);
        Tri(p, 854, 466, 14, 14, MathHelper.PiOver2, Wh);
    }

    // ------------------------------------------------------------------ the name

    private static void NamePane(Pen p, Data d, bool blink)
    {
        float x0 = 1130, y0 = 50, x1 = 1480, y1 = 470;
        p.Rect(x0, y0, x1 - x0, y1 - y0, Name);
        p.Line(x0, y0, x1, y0, 3, Yel);
        p.Line(x0, y0, x0, y1, 3, Yel);
        string nm = (d.Ship ?? "").ToUpperInvariant();
        int sp = nm.IndexOf(' ');
        string big = Clip(sp > 0 && sp <= 9 ? nm.Substring(0, sp) : nm, 9), rest = sp > 0 && sp <= 9 ? Clip(nm.Substring(sp + 1), 24) : "";
        if (big.Length == 0) big = "SHIP";
        float sz = Math.Min(72, 300f / Math.Max(1, big.Length) / 0.62f);
        float cy = (y0 + y1) / 2;
        // a white bar under the name, like the logo's base
        T(p, big, (x0 + x1) / 2, cy - 12, sz, Wh, Align.Center, false);
        p.Rect((x0 + x1) / 2 - 140, cy + sz * 0.62f, 280, 6, Wh);
        T(p, rest, (x0 + x1) / 2, cy + sz * 0.62f + 24, 9, Txt, Align.Center);
        T(p, "SHIP SERVICES", (x0 + x1) / 2, y1 - 24, 7, TxtD, Align.Center);
        if (d.Leaks > 0 && blink) T(p, "AIR LEAK " + d.Leaks, (x0 + x1) / 2, y0 + 30, 9, Red, Align.Center);
    }
}
