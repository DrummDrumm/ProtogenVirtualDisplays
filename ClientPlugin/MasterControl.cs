using System;
using System.Collections.Generic;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The master control screen, in a cyan look: the fusion reactor as a ring schematic (one clamp module per twentieth
/// of its load lit green, the injectors pulsing while it makes power), the reactor cycle's state in big letters, four
/// live traces of the last minute (reactor output, bus load, battery flow, drive thrust), each scaled to its own
/// range, and a pressure strip for the water and oxygen tanks. The reading is in MasterControlRead.cs; this file draws
/// only, so the preview can run it.
/// </summary>
internal static partial class MasterControl
{
    internal sealed class Data
    {
        public double ReadAt = -100;
        public string Ship = "";
        public DriveStatus.Data D = new DriveStatus.Data();
        public PowerGrid.Data P = new PowerGrid.Data();
        public readonly Orange.History Out = new Orange.History(60), Load = new Orange.History(60), Flow = new Orange.History(60), Thr = new Orange.History(60);
        public int Samples;
    }

    private static readonly Color Bg = new Color(2, 6, 14), Grid = new Color(10, 22, 38), Cy = new Color(80, 200, 240), CyL = new Color(175, 235, 255),
        CyD = new Color(30, 80, 110), CyM = new Color(50, 140, 180), Grn = new Color(90, 245, 150), GrnD = new Color(30, 110, 70),
        Edge = new Color(220, 205, 245), Red = new Color(240, 40, 85), Yel = new Color(230, 220, 90), Wh = new Color(225, 240, 250), Gry = new Color(110, 130, 150);

    private const float Fs = 1.2f;

    private static void T(Pen p, string s, float x, float y, float sz, Color c, Align a = Align.Left, bool mono = false)
    {
        if (!string.IsNullOrEmpty(s)) p.Text(s, x, y - sz * Fs * 0.5f, sz * Fs, c, a, mono);
    }

    /// <summary>The reactor cycle's state and its colour.</summary>
    public static (string Text, Color C, bool Blink) State(Data d)
    {
        var P = d.P;
        float load = P.ReacLoad;
        if (P.Reactors == 0) return ("NO REACTOR", Red, false);
        if (P.ReactorsOn == 0) return ("PENDING", Red, true);
        if (!float.IsNaN(load) && load > 0.97f) return ("OVERLOAD", Red, true);
        if (!float.IsNaN(load) && load > 0.88f) return ("HIGH LOAD", Yel, false);
        if (P.ReacMW <= 0.0005) return ("IDLE", Cy, false);
        return ("ONLINE", Grn, false);
    }

    /// <summary>Wide: the reactor left, the controls right (1400 x 780). Tall: stacked (800 x 1240).</summary>
    /// <param name="detailed">The detailed reactor drawing (MasterReactor.cs), closer to the show, in place of the ring schematic.</param>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t, bool detailed = false)
    {
        p.Rect(x0, y0, W, H, Bg);
        bool wide = W > H * 1.15f;
        float dw = wide ? 1400 : 800, dh = wide ? 780 : 1240;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        for (float x = 30; x < dw; x += 30) pen.Rect(x, 0, 1, dh, Grid);
        for (float y = 30; y < dh; y += 30) pen.Rect(0, y, dw, 1, Grid);
        if (wide)
        {
            if (detailed) ReactorDetailed(pen, d, 40, 40, 680, 700, t); else Reactor(pen, d, 40, 40, 680, 700, t);
            Controls(pen, d, 720, 60, 1370, 700, t);
            Pressure(pen, d, 40, 716, 1370, 760);
        }
        else
        {
            if (detailed) ReactorDetailed(pen, d, 40, 30, 760, 650, t); else Reactor(pen, d, 40, 30, 760, 650, t);
            Controls(pen, d, 30, 680, 770, 1150, t);
            Pressure(pen, d, 30, 1170, 770, 1220);
        }
    }

    // ------------------------------------------------------------------ the reactor

    private static void Reactor(Pen p, Data d, float x0, float y0, float x1, float y1, double t)
    {
        p.Box(x0, y0, x1, y1, 2, Edge);
        float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, R = Math.Min(x1 - x0, y1 - y0) * 0.42f;
        var P = d.P;
        float load = float.IsNaN(P.ReacLoad) ? 0 : MathHelper.Clamp(P.ReacLoad, 0, 1);
        bool on = P.ReactorsOn > 0, making = P.ReacMW > 0.0005;
        // the shell: two rings with ribs between
        p.Ring(cx, cy, R, 3, Cy, Bg);
        p.Ring(cx, cy, R * 0.86f, 2, CyM, Bg);
        p.Arc(cx, cy, R * 0.93f, 0, 360, 10, A(CyD, 0.8f), 6);
        for (int i = 0; i < 36; i++)
        {
            double a = MathHelper.ToRadians(i * 10.0);
            float co = (float)Math.Cos(a), si = (float)Math.Sin(a);
            p.Line(cx + R * 0.86f * co, cy + R * 0.86f * si, cx + R * co, cy + R * si, 1.5f, CyM);
        }
        p.Ring(cx, cy, R * 0.62f, 1.5f, CyD, Bg);
        // the clamp modules round the outside: lit green up to the load
        int n = 20, lit = (int)Math.Round(load * n);
        for (int i = 0; i < n; i++)
        {
            double a = MathHelper.ToRadians(-90 + i * 360.0 / n);
            float co = (float)Math.Cos(a), si = (float)Math.Sin(a);
            float mx = cx + (R + 12) * co, my = cy + (R + 12) * si;
            bool g = on && i < lit;
            p.Line(cx + R * co, cy + R * si, mx + 14 * co, my + 14 * si, 4, g ? Grn : Cy);
            p.Line(mx - 9 * si, my + 9 * co, mx + 9 * si, my - 9 * co, 6, g ? Grn : CyM);
            p.Dot(mx + 18 * co, my + 18 * si, 4, g ? Grn : CyD);
        }
        // the end caps top and bottom: the injector housings
        foreach (int s in new[] { -1, 1 })
        {
            float hy = cy + s * R * 0.78f;
            p.Rect(cx - R * 0.26f, hy - R * 0.12f, R * 0.52f, R * 0.24f, Bg);
            p.Box(cx - R * 0.26f, hy - R * 0.12f, cx + R * 0.26f, hy + R * 0.12f, 2, Cy);
            p.Box(cx - R * 0.16f, hy - R * 0.07f, cx + R * 0.16f, hy + R * 0.07f, 1.5f, CyM);
            p.Line(cx, hy - s * R * 0.12f, cx, cy + s * R * 0.42f, 3, Cy);
            for (int j = -2; j <= 2; j++) p.Rect(cx + j * R * 0.08f - 4, hy - 4, 8, 8, on && Math.Abs(j) <= (int)(load * 3) ? Grn : CyD);
        }
        // the injectors: a lattice of dots in the core, pulsing outward while it makes power
        double pulse = making ? (t * (0.6 + load * 1.6)) % 1.0 : -1;
        for (int row = -3; row <= 3; row++)
            for (int col = -4; col <= 4; col++)
            {
                if ((row + col) % 2 != 0) continue;
                float ix = cx + col * R * 0.13f, iy = cy + row * R * 0.12f;
                float dist = (float)Math.Sqrt(col * col / 16f + row * row / 9f);
                if (dist > 1.05f) continue;
                bool hot = pulse >= 0 && Math.Abs(dist - pulse) < 0.18;
                p.Dot(ix, iy, hot ? 7 : 5, hot ? CyL : making ? Cy : CyD);
                p.Dot(ix, iy, 2, Bg);
            }
        p.Dot(cx, cy, 9, making ? CyL : CyM);
        // the readout in the corners
        T(p, "R" + Math.Max(0, P.Reactors).ToString(C) + "  " + Orange.MW(P.ReacMW), x0 + 16, y0 + 20, 12, Cy, Align.Left, true);
        T(p, "MAX " + Orange.MW(P.ReacMax), x1 - 16, y0 + 20, 12, Gry, Align.Right, true);
        T(p, "LOAD " + Orange.Pct(P.ReacLoad), x0 + 16, y1 - 20, 12, load > 0.88f ? Red : Cy, Align.Left, true);
        T(p, P.ReactorsOn + " OF " + P.Reactors + " ON", x1 - 16, y1 - 20, 12, Gry, Align.Right, true);
    }

    // ------------------------------------------------------------------ the controls: state and traces

    private static void Controls(Pen p, Data d, float x0, float y0, float x1, float y1, double t)
    {
        p.Box(x0, y0, x1, y1, 2, Edge);
        // header: MASTER CONTROL on a bar with a pin at each end
        T(p, "MASTER CONTROL", x0 + 50, y0 + 34, 22, CyL);
        p.Line(x0 + 26, y0 + 54, x0 + 400, y0 + 54, 3, Cy);
        p.Box(x0 + 20, y0 + 48, x0 + 34, y0 + 60, 2, Cy);
        p.Box(x0 + 396, y0 + 48, x0 + 410, y0 + 60, 2, Cy);
        var (state, sc, blink) = State(d);
        bool show = !blink || ((int)(t * 2)) % 2 == 0;
        // both lines end at one column and the state follows it, so no text has to be measured
        float col = x0 + Math.Min(330, (x1 - x0) * 0.5f);
        T(p, "REACTOR CYCLE", col, y0 + 96, 30, Wh, Align.Right);
        T(p, "START UP [Y/N]:", col, y0 + 136, 30, Wh, Align.Right);
        if (show) T(p, state, col + 14, y0 + 136, 30, sc);
        var P = d.P; var D = d.D;
        float top = y0 + 170, h = (y1 - 16 - top) / 4;
        Trace(p, d.Out, x0 + 20, top, x1 - 20, top + h - 14, "REACTOR OUTPUT", Orange.MW(P.ReacMW), Cy, d.Samples);
        Trace(p, d.Load, x0 + 20, top + h, x1 - 20, top + 2 * h - 14, "BUS LOAD", Orange.Pct(P.Load), Cy, d.Samples);
        Trace(p, d.Flow, x0 + 20, top + 2 * h, x1 - 20, top + 3 * h - 14, "BATTERY FLOW", (P.BatOut - P.BatIn >= 0 ? "OUT " : "IN ") + Orange.MW(Math.Abs(P.BatOut - P.BatIn)), Yel, d.Samples);
        Trace(p, d.Thr, x0 + 20, top + 3 * h, x1 - 20, top + 4 * h - 14, "DRIVE THRUST", Orange.Pct(D.Thr), Cy, d.Samples);
    }

    /// <summary>A trace of the last minute, scaled to its own range, with ticks every 5 s and its name and value.</summary>
    private static void Trace(Pen p, Orange.History h, float x0, float y0, float x1, float y1, string name, string val, Color c, int samples)
    {
        var v = h.Last(60);
        float lo = float.MaxValue, hi = float.MinValue;
        int first = Math.Max(0, 60 - samples);
        for (int i = first; i < v.Count; i++) { if (float.IsNaN(v[i])) continue; lo = Math.Min(lo, v[i]); hi = Math.Max(hi, v[i]); }
        if (lo > hi) { lo = 0; hi = 1; }
        float span = hi - lo, pad = Math.Max(span * 0.15f, Math.Max(Math.Abs(hi), 1e-3f) * 0.02f);
        lo -= pad; hi += pad;
        float gx0 = x0 + 46, gx1 = x1 - 4;
        T(p, name, x1, y0 + 2, 9, Gry, Align.Right, true);
        T(p, val, gx0 + 6, y0 + 2, 9, c, Align.Left, true);
        // axis: a bracket at the left with the range, a dashed mid line, ticks along the bottom
        p.Line(gx0, y0 + 10, gx0, y1, 1.5f, Cy);
        p.Line(gx0 - 6, y0 + 10, gx0, y0 + 10, 1.5f, Cy); p.Line(gx0 - 6, y1, gx0, y1, 1.5f, Cy);
        T(p, Num(hi), gx0 - 10, y0 + 12, 7, Gry, Align.Right, true);
        T(p, Num(lo), gx0 - 10, y1 - 2, 7, Gry, Align.Right, true);
        float mid = (y0 + 10 + y1) / 2;
        Orange.Dashed(p, gx0, mid, gx1, mid, CyD, 1, 4, 6);
        for (int i = 0; i <= 12; i++)
        {
            float x = gx0 + (gx1 - gx0) * i / 12f;
            p.Line(x, y1 - (i % 3 == 0 ? 8 : 4), x, y1, 1, Cy);
            if (i % 3 == 0) T(p, i == 12 ? "NOW" : "-" + ((12 - i) * 5).ToString(C) + "S", x, y1 + 8, 6, Gry, Align.Center, true);
        }
        // the line: oldest left
        float px = float.NaN, py = 0;
        for (int i = first; i < v.Count; i++)
        {
            if (float.IsNaN(v[i])) { px = float.NaN; continue; }
            float x = gx0 + (gx1 - gx0) * i / 59f, y = y1 - (y1 - y0 - 12) * (v[i] - lo) / (hi - lo);
            if (!float.IsNaN(px)) p.Line(px, py, x, y, 2, c);
            px = x; py = y;
        }
        if (!float.IsNaN(px)) p.Dot(px, py, 3.5f, c == Yel ? Yel : CyL);
    }

    private static string Num(float v)
    {
        float a = Math.Abs(v);
        return a >= 100 ? v.ToString("0", C) : a >= 10 ? v.ToString("0.0", C) : v.ToString("0.00", C);
    }

    // ------------------------------------------------------------------ the pressure strip

    private static void Pressure(Pen p, Data d, float x0, float y0, float x1, float y1)
    {
        p.Box(x0, y0, x1, y1, 1.5f, Edge);
        float w = x1 - x0, ym = (y0 + y1) / 2;
        T(p, "PRESSURE CONTROL", x1 - 16, ym, 12, Cy, Align.Right);
        var D = d.D;
        float bw = (w - 200) / 2 - 20;
        Bar(p, x0 + 16, ym, bw, D.Water, D.Prop + " " + (D.Electric ? Orange.Pct(D.Water) : Orange.Vol(D.WaterL)), !float.IsNaN(D.Water) && D.Water < 0.1f);
        Bar(p, x0 + 36 + bw, ym, bw, D.O2, "O2 " + Orange.Vol(D.O2L), !float.IsNaN(D.O2) && D.O2 < 0.2f);
    }

    private static void Bar(Pen p, float x, float ym, float w, float f, string label, bool low)
    {
        T(p, label, x, ym, 9, low ? Red : Gry, Align.Left, true);
        float lw = Math.Min(150, w * 0.4f), bx = x + lw, bw = w - lw;
        int n = 24, lit = float.IsNaN(f) ? 0 : (int)Math.Round(MathHelper.Clamp(f, 0, 1) * n);
        float cw = bw / n;
        for (int i = 0; i < n; i++) p.Rect(bx + i * cw, ym - 7, cw - 3, 14, i < lit ? (low ? Red : Cy) : CyD);
    }
}
