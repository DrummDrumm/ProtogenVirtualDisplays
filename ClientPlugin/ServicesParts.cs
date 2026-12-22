using System;
using System.Collections.Generic;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The services panel split in three for more detail, each an 800 x 600 design in the same yellow-on-navy look: air and
/// doors (every room's air and every door by name), services (the list, the status pies, and what is filling or
/// draining with its level), and tanks (up to eight tank cards with their history, beside the ship's name).
/// </summary>
internal static partial class Services
{
    public const int Whole = 0, AirPart = 1, SvcPart = 2, TankPart = 3;

    /// <summary>One of the three parts into W x H (letterboxed); Whole draws the long panel.</summary>
    public static void DrawPart(IPaint p, Data d, int part, float x0, float y0, float W, float H, double t)
    {
        if (part == Whole) { Draw(p, d, x0, y0, W, H, t); return; }
        p.Rect(x0, y0, W, H, Bg);
        const float dw = 800, dh = 600;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        pen.Rect(6, 6, 788, 588, Panel);
        pen.Rect(6, 6, 788, 3, Edge);
        pen.Rect(6, 584, 788, 10, new Color(120, 200, 230));
        pen.Rect(6, 580, 788, 4, CyD);
        bool blink = ((int)(t * 2)) % 2 == 0;
        string title = part == AirPart ? "AIR AND DOORS" : part == SvcPart ? "SERVICES" : "STORES";
        pen.Rect(30, 22, 170, 22, Lime);
        T(pen, title, 115, 33, 8, Name, Align.Center);
        T(pen, Clip((d.Ship ?? "").ToUpperInvariant(), 30), 770, 33, 8, TxtD, Align.Right);
        if (part == AirPart) AirPanel(pen, d, blink);
        else if (part == SvcPart) SvcPanel(pen, d, blink);
        else TankPanel(pen, d, blink);
    }

    private static string StateText(int s, bool door) => door ? (s == 1 ? "CLOSED" : s == 2 ? "MOVING" : s == 3 ? "OPEN" : "OFF") : (s == 1 ? "SEALED" : s == 2 ? "THIN AIR" : s == 3 ? "LEAK" : "OFF");

    private static void AirPanel(Pen p, Data d, bool blink)
    {
        // the room-air slider
        float sx = 52, sy0 = 100, sy1 = 556;
        p.Box(sx - 14, sy0, sx + 14, sy1, 1.5f, Yel);
        float air = V(d.Air);
        p.Rect(sx - 9, sy1 - 5 - (sy1 - sy0 - 10) * air, 18, (sy1 - sy0 - 10) * air, d.Air < 0.5f ? Red : Lime);
        T(p, "AIR", sx, sy0 - 26, 8, Txt, Align.Center);
        T(p, Pct(d.Air), sx, sy0 - 12, 7, d.Air < 0.5f ? Red : Yel, Align.Center);

        // the rooms
        float x0 = 96, x1 = 470;
        p.Box(x0, 62, x1, 566, 1.5f, Yel);
        T(p, "ROOMS  " + d.VentsSealed + "/" + d.VentCount + " SEALED", x0 + 14, 80, 8, Yel);
        int n = Math.Min(13, d.Rooms.Count);
        if (n == 0) T(p, d.VentCount == 0 ? "NO VENTS" : "ALL SEALED", (x0 + x1) / 2, 300, 9, d.VentCount == 0 ? TxtD : Lime, Align.Center);
        int top = ScreenUi.Scroll(p, "rooms", x0, 62, x1, 566, d.Rooms.Count, n);
        for (int i = 0; i < n; i++)
        {
            var r = d.Rooms[top + i]; float y = 112 + i * 34;
            Pill(p, x0 + 34, y, r.State, blink);
            T(p, Clip(r.Name.ToUpperInvariant(), 20), x0 + 60, y - 6, 7, Txt);
            var c = r.State == 3 ? Red : r.State == 2 ? Amb : r.State == 1 ? Lime : TxtD;
            T(p, StateText(r.State, false), x1 - 14, y - 6, 6.5f, c, Align.Right);
            p.Rect(x0 + 60, y + 7, x1 - x0 - 140, 5, YelD);
            p.Rect(x0 + 60, y + 7, (x1 - x0 - 140) * V(r.Air), 5, c);
            T(p, Pct(r.Air), x1 - 14, y + 9, 6.5f, Txt, Align.Right);
        }
        if (d.Rooms.Count > top + n) T(p, "+" + (d.Rooms.Count - top - n) + " MORE", x1 - 14, 556, 6, TxtD, Align.Right);

        // the doors
        x0 = 490; x1 = 772;
        p.Box(x0, 62, x1, 566, 1.5f, Yel);
        // doors and airlocks counted apart; the open ones listed, doors first
        T(p, "DOORS " + d.DoorsClosed + "/" + d.DoorCount + (d.AirlockCount > 0 ? "  AIRLOCKS " + d.AirlocksClosed + "/" + d.AirlockCount : "") + " CLOSED", x0 + 14, 80, 8, Yel);
        var open = new List<(string Name, int State)>(d.DoorList);
        open.AddRange(d.AirlockList);
        int nd = Math.Min(15, open.Count);
        bool none = d.DoorCount + d.AirlockCount == 0;
        if (nd == 0) T(p, none ? "NO DOORS" : "ALL CLOSED", (x0 + x1) / 2, 300, 9, none ? TxtD : Lime, Align.Center);
        top = ScreenUi.Scroll(p, "open doors", x0, 62, x1, 566, open.Count, nd);
        for (int i = 0; i < nd; i++)
        {
            var r = open[top + i]; float y = 110 + i * 30;
            Pill(p, x0 + 32, y, r.State, blink && r.State == 3);
            T(p, Clip(r.Name.ToUpperInvariant(), 18), x0 + 58, y, 7, Txt);
            var c = r.State == 3 ? Red : r.State == 2 ? Amb : r.State == 1 ? Lime : TxtD;
            T(p, StateText(r.State, true), x1 - 12, y, 6.5f, c, Align.Right);
        }
        if (open.Count > top + nd) T(p, "+" + (open.Count - top - nd) + " MORE", x1 - 12, 556, 6, TxtD, Align.Right);
        if (d.Leaks > 0 && blink) T(p, "AIR LEAK " + d.Leaks, 400, 33, 9, Red, Align.Center);
    }

    private static float V(float v) => float.IsNaN(v) ? 0 : MathHelper.Clamp(v, 0, 1);

    private static void SvcPanel(Pen p, Data d, bool blink)
    {
        // the list in its bracket
        float x0 = 30, y0 = 62, x1 = 480, y1 = 566, c = 30;
        p.Line(x0 + c, y0, x1, y0, 2.5f, Yel); p.Line(x0, y0 + c, x0 + c, y0, 2.5f, Yel); p.Line(x0, y0 + c, x0, y1 - c, 2.5f, Yel);
        p.Line(x0, y1 - c, x0 + c, y1, 2.5f, Yel); p.Line(x0 + c, y1, x1, y1, 2.5f, Yel);
        p.Line(x1, y0, x1, y0 + 44, 2.5f, Yel); p.Line(x1, y1 - 44, x1, y1, 2.5f, Yel);
        int n = Math.Min(8, d.List.Count);
        float rh = (y1 - y0 - 30) / 8f;
        for (int i = 0; i < n; i++)
        {
            var s = d.List[i];
            float ry = y0 + 16 + i * rh, rx = x0 + 30, rw = x1 - x0 - 100;
            p.Rect(rx, ry, rw, rh - 8, Mix(Cy, Panel, i % 2 == 0 ? 0.55f : 0.68f));
            T(p, s.Label, rx + 12, ry + 15, 9, Wh);
            p.Rect(rx + 12, ry + rh - 22, rw - 24, 6, CyD);
            p.Rect(rx + 12, ry + rh - 22, (rw - 24) * V(s.V), 6, s.State == 3 ? Red : s.State == 2 ? Amb : Wh);
            float px = x1 - 62;
            p.Rect(px, ry + 6, 52, rh - 20, s.State == 3 ? (blink ? Red : Mix(Red, Panel, 0.4f)) : s.State == 2 ? Amb : Mix(Cy, Wh, 0.4f));
            T(p, s.Val, px + 26, ry + 6 + (rh - 20) / 2, 8, Name, Align.Center);
        }

        // the status pies
        float bx0 = 500, bx1 = 772;
        p.Box(bx0, 62, bx1, 330, 2, Yel);
        p.Rect(bx0 + 10, 72, bx1 - bx0 - 20, 16, Lime);
        T(p, "STATUS", (bx0 + bx1) / 2, 80, 7, Name, Align.Center);
        var dl = new (string L, int On, int N)[] { ("SEAL", d.VentsSealed, d.VentCount), ("DOOR", d.DoorsClosed, d.DoorCount), ("DOCK", d.DocksLocked, d.Docks), ("GEN", d.GensOn, d.Gens), ("GRAV", d.GravOn, d.Grav), ("MED", d.MedOn, d.Med) };
        var lists = new Cat?[] { Cat.Vents, Cat.Doors, Cat.Dock, Cat.Generators, Cat.Gravity, Cat.Medical };
        for (int i = 0; i < 6; i++)
        {
            float cx = bx0 + 46 + (i % 3) * 90, cy = 140 + (i / 3) * 100;
            ScreenUi.Opens(p, cx - 32, cy - 32, 64, 82, lists[i]);
            var m = dl[i];
            float f = m.N > 0 ? (float)m.On / m.N : 0;
            p.Dot(cx, cy, 30, Mix(Wh, Panel, 0.85f));
            if (f > 0) for (float rr = 3; rr <= 25; rr += 3) p.Arc(cx, cy, rr, -90, -90 + 360 * f, 3.6f, m.On < m.N && i < 2 ? Amb : Wh, 6);
            p.Arc(cx, cy, 30, 0, 360, 2, Yel, 10);
            T(p, m.L + " " + (m.N == 0 ? "-" : m.On + "/" + m.N), cx, cy + 42, 6.5f, Txt, Align.Center);
        }

        // what is filling and what is draining, with its level
        p.Box(bx0, 346, bx1, 566, 2, Yel);
        var tl = new[] { "O2", d.Gas2Short, "BAT", "AIR", "ICE", "CRGO" };
        var tv = new[] { d.O2, d.Water, d.Pwr, d.Air, d.Ice, d.Cargo };
        for (int i = 0; i < 6; i++)
        {
            float x = bx0 + 46 + (i % 3) * 90, y = i < 3 ? 380 : 482;
            int tr = d.Trend[i];
            Tri(p, x - 16, y, 22, 18, 0, tr > 0 ? Lime : YelD);
            Tri(p, x - 16, y + 26, 22, 18, MathHelper.Pi, tr < 0 ? Amb : YelD);
            p.Rect(x - 30, y + 11, 28, 2, Yel);
            T(p, tl[i], x + 6, y + 2, 7, Txt);
            T(p, Pct(tv[i]), x + 6, y + 22, 7, Yel);
            T(p, tr > 0 ? "FILLING" : tr < 0 ? "DRAINING" : "STEADY", x - 4, y + 48, 5.5f, tr > 0 ? Lime : tr < 0 ? Amb : TxtD, Align.Center);
        }
    }

    private static void TankPanel(Pen p, Data d, bool blink)
    {
        // up to eight cards, two columns
        int n = Math.Min(8, d.Tanks.Count);
        if (n == 0) T(p, "NO GAS TANKS", 280, 300, 9, TxtD, Align.Center);
        int top = ScreenUi.Scroll(p, "tank cards", 30, 62, 534, 566, d.Tanks.Count, n, 2);
        for (int i = 0; i < n && top + i < d.Tanks.Count; i++)
        {
            var tk = d.Tanks[top + i];
            float x = 30 + (i % 2) * 258, y = 62 + (i / 2) * 126;
            p.Box(x, y, x + 246, y + 114, 1.5f, Yel);
            // the graph
            p.Rect(x + 8, y + 8, 70, 98, Mix(Wh, Panel, 0.15f));
            int hn = tk.Hist.Count;
            for (int j = 0; j < hn && j < 10; j++)
            {
                float v = V(tk.Hist[hn - Math.Min(hn, 10) + j]), bh = 88 * v;
                p.Rect(x + 12 + j * 6.4f, y + 102 - bh, 5, bh, Cy);
            }
            var tc = tk.State == 3 ? Red : tk.State == 1 ? Lime : tk.State == -1 ? Amb : Wh;
            T(p, tk.Code, x + 88, y + 18, 12, tc);
            T(p, Clip(tk.Name.ToUpperInvariant(), 16), x + 88, y + 40, 6, TxtD);
            T(p, "CONTENT " + Pct(tk.Fill), x + 88, y + 58, 7, Txt);
            T(p, "STATUS " + tk.Status, x + 88, y + 76, 7, tc);
            T(p, "CAP " + tk.Cap, x + 88, y + 94, 7, Txt);
        }
        if (d.Tanks.Count > top + n) T(p, "+" + (d.Tanks.Count - top - n) + " MORE", 534, 572, 6, TxtD, Align.Right);

        // the name pane, with the totals under the name
        float x0 = 560, y0 = 62, x1 = 772, y1 = 566;
        p.Rect(x0, y0, x1 - x0, y1 - y0, Name);
        p.Line(x0, y0, x1, y0, 3, Yel);
        p.Line(x0, y0, x0, y1, 3, Yel);
        string nm = (d.Ship ?? "").ToUpperInvariant();
        int sp = nm.IndexOf(' ');
        string big = Clip(sp > 0 && sp <= 9 ? nm.Substring(0, sp) : nm, 9);
        if (big.Length == 0) big = "SHIP";
        float sz = Math.Min(52, 180f / Math.Max(1, big.Length) / 0.62f), cx = (x0 + x1) / 2;
        T(p, big, cx, 180, sz, Wh, Align.Center, false);
        p.Rect(cx - 80, 180 + sz * 0.62f, 160, 5, Wh);
        var tot = new (string L, float V)[] { ("OXYGEN", d.O2), (d.Gas2, d.Water), ("ICE", d.Ice), ("POWER", d.Pwr) };
        for (int i = 0; i < 4; i++)
        {
            float y = 300 + i * 52;
            T(p, tot[i].L, x0 + 18, y, 7, TxtD);
            T(p, Pct(tot[i].V), x1 - 18, y, 8, Yel, Align.Right);
            p.Rect(x0 + 18, y + 14, x1 - x0 - 36, 6, YelD);
            p.Rect(x0 + 18, y + 14, (x1 - x0 - 36) * V(tot[i].V), 6, Lime);
        }
        if (d.Leaks > 0 && blink) T(p, "AIR LEAK " + d.Leaks, cx, 100, 8, Red, Align.Center);
    }
}
