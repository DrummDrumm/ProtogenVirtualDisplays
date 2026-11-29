using System;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The master control screen's detailed reactor, drawn closer to the show: a glowing translucent shell with a panelled
/// band and a mesh fading into the dark core, hexagonal injector housings top and bottom with crossbars, spikes and a
/// port on a V bracket, side ports, a linked cage of T clamps round the outside with green pads between them (lit with
/// the load), and a mirrored field of injector pods that pulse outward while it makes power. Game-free like the rest.
/// </summary>
internal static partial class MasterControl
{
    private static readonly Color Sh = new Color(60, 185, 255), ShL = new Color(170, 235, 255), Spk = new Color(175, 240, 110), Deep = new Color(6, 26, 44);

    private static void E(Pen p, float x, float y, float rx, float ry, Color c) => p.P.Ellipse(p.X + x * p.K, p.Y + y * p.K, Math.Max(0.6f, rx * p.K), Math.Max(0.6f, ry * p.K), c);
    private static void Tr(Pen p, float x, float y, float w, float h, float rot, Color c) => p.P.Tri(p.X + x * p.K, p.Y + y * p.K, w * p.K, h * p.K, rot, c);
    private static void Sq(Pen p, float x, float y, float s, Color c) => p.Rect(x - s / 2, y - s / 2, s, s, c);

    private static void ReactorDetailed(Pen p, Data d, float x0, float y0, float x1, float y1, double t)
    {
        p.Box(x0, y0, x1, y1, 2, Edge);
        float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, R = Math.Min(x1 - x0, y1 - y0) * 0.395f;
        var P = d.P;
        float load = float.IsNaN(P.ReacLoad) ? 0 : MathHelper.Clamp(P.ReacLoad, 0, 1);
        bool on = P.ReactorsOn > 0, making = P.ReacMW > 0.0005;
        float glow = on ? 1f : 0.7f;
        Color G(Color c, float a) => A(c, a * glow);

        // ---- the glow round it and the shell: a filled disc, a panelled band lit from the top left, the core fading dark
        p.Dot(cx, cy, R * 1.12f, A(Sh, 0.05f));
        p.Dot(cx, cy, R * 0.98f, G(Sh, 0.42f));
        for (int i = 0; i < 32; i++)
        {
            float a0 = i * 360f / 32, a1 = a0 + 360f / 32 - 1.2f;
            double mid = MathHelper.ToRadians(a0 + 5.6f - 225);
            float lit = 0.22f + 0.28f * (float)(0.5 + 0.5 * Math.Cos(mid));
            p.Arc(cx, cy, R * 0.885f, a0 + 0.6f, a1, R * 0.15f, G(i % 2 == 0 ? ShL : Sh, lit), 4);
        }
        p.Arc(cx, cy, R * 0.975f, 0, 360, 2, G(ShL, 0.9f), 6);
        p.Dot(cx, cy, R * 0.80f, Deep);
        p.Dot(cx, cy, R * 0.80f, G(Sh, 0.16f));
        p.Dot(cx, cy, R * 0.72f, A(Bg, 0.55f));
        p.Dot(cx, cy, R * 0.62f, A(Bg, 0.8f));
        p.Dot(cx, cy, R * 0.52f, Bg);
        p.Arc(cx, cy, R * 0.80f, 0, 360, 1.5f, G(ShL, 0.7f), 6);
        // the mesh: a hex field of fine dots, brighter towards the shell
        float sp = R * 0.055f;
        for (int row = -20; row <= 20; row++)
            for (int col = -20; col <= 20; col++)
            {
                float u = (col + (row & 1) * 0.5f) * sp, v = row * sp * 0.866f;
                float r = (float)Math.Sqrt(u * u + v * v) / R;
                if (r < 0.5f || r > 0.78f) continue;
                p.Dot(cx + u, cy + v, Math.Max(0.8f, R * 0.006f), G(ShL, 0.08f + 0.5f * (r - 0.5f) / 0.28f));
            }

        // ---- the cage: links round the outside, T clamps on every other node and pads between, green up to the load
        int n = 32, pads = 0;
        for (int i = 0; i < n; i++) if (i % 2 == 1 && Open(i, n)) pads++;
        int litPads = on ? (int)Math.Round(load * pads) : 0, pad = 0;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            float a = Ang(i, n), b = Ang(j, n);
            if (Open(i, n) && Open(j, n))
            {
                p.Line(cx + R * 1.06f * Cos(a), cy + R * 1.06f * Sin(a), cx + R * 1.06f * Cos(b), cy + R * 1.06f * Sin(b), R * 0.035f, G(CyM, 0.85f));
                p.Line(cx + R * 1.01f * Cos(a), cy + R * 1.01f * Sin(a), cx + R * 1.01f * Cos(b), cy + R * 1.01f * Sin(b), 1.5f, G(ShL, 0.8f));
                float m = (a + b) / 2;
                p.Line(cx + R * 0.97f * Cos(m), cy + R * 0.97f * Sin(m), cx + R * 1.06f * Cos(m), cy + R * 1.06f * Sin(m), 2, G(Sh, 0.8f));
            }
            if (!Open(i, n)) continue;
            float co = Cos(a), si = Sin(a);
            if (i % 2 == 0)
            {
                // a T clamp: a strut out from the shell, a crossbar, a tip
                bool g = on && load > 0.05f;
                p.Line(cx + R * 0.95f * co, cy + R * 0.95f * si, cx + R * 1.17f * co, cy + R * 1.17f * si, R * 0.022f, G(ShL, 0.9f));
                float bx = cx + R * 1.12f * co, by = cy + R * 1.12f * si, h = R * 0.05f;
                p.Line(bx - h * si, by + h * co, bx + h * si, by - h * co, R * 0.03f, G(ShL, 0.95f));
                p.Dot(cx + R * 1.19f * co, cy + R * 1.19f * si, R * 0.017f, g ? Grn : G(Sh, 0.9f));
                p.Line(cx + R * 1.03f * co - h * 0.6f * si, cy + R * 1.03f * si + h * 0.6f * co, cx + R * 1.03f * co + h * 0.6f * si, cy + R * 1.03f * si - h * 0.6f * co, R * 0.02f, G(Sh, 0.9f));
            }
            else
            {
                bool g = pad++ < litPads;
                Sq(p, cx + R * 1.07f * co, cy + R * 1.07f * si, R * 0.055f, g ? Grn : G(GrnD, 0.8f));
                Sq(p, cx + R * 1.07f * co, cy + R * 1.07f * si, R * 0.028f, g ? A(Color.White, 0.5f) : G(Sh, 0.25f));
            }
        }

        // ---- side ports at three and nine
        foreach (int sx in new[] { -1, 1 })
        {
            float px0 = cx + sx * R * 0.80f, px1 = cx + sx * R * 0.93f;
            p.Rect(Math.Min(px0, px1), cy - R * 0.07f, R * 0.13f, R * 0.14f, G(Sh, 0.55f));
            p.Box(Math.Min(px0, px1), cy - R * 0.07f, Math.Max(px0, px1), cy + R * 0.07f, 1.5f, G(ShL, 0.9f));
            Tr(p, cx + sx * R * 0.74f, cy, R * 0.11f, R * 0.09f, sx > 0 ? -MathHelper.PiOver2 : MathHelper.PiOver2, G(ShL, 0.7f));
            Sq(p, cx + sx * R * 1.0f, cy, R * 0.06f, on ? Grn : G(GrnD, 0.8f));
        }

        // ---- the injector housings top and bottom
        double pulse = making ? (t * (0.6 + load * 1.6)) % 1.0 : -1;
        foreach (int s in new[] { -1, 1 })
        {
            float Y(float v) => cy + s * v * R;
            float X(float u) => cx + u * R;
            // the outer plate and its post
            p.Rect(X(-0.30f), Math.Min(Y(1.02f), Y(1.10f)), R * 0.60f, R * 0.08f, G(Sh, 0.75f));
            p.Box(X(-0.30f), Math.Min(Y(1.02f), Y(1.10f)), X(0.30f), Math.Max(Y(1.02f), Y(1.10f)), 1.5f, G(ShL, 0.9f));
            p.Line(X(0), Y(1.10f), X(0), Y(1.18f), R * 0.025f, G(ShL, 0.9f));
            p.Line(X(-0.05f), Y(1.15f), X(0.05f), Y(1.15f), R * 0.025f, G(ShL, 0.9f));
            Sq(p, X(-0.22f), Y(1.06f), R * 0.05f, on ? Grn : G(GrnD, 0.8f));
            Sq(p, X(0.22f), Y(1.06f), R * 0.05f, on ? Grn : G(GrnD, 0.8f));
            // the hexagonal body with its side wedges
            p.Rect(X(-0.24f), Math.Min(Y(0.64f), Y(1.03f)), R * 0.48f, R * 0.39f, Deep);
            p.Rect(X(-0.24f), Math.Min(Y(0.64f), Y(1.03f)), R * 0.48f, R * 0.39f, G(Sh, 0.68f));
            Tr(p, X(-0.30f), Y(0.835f), R * 0.39f, R * 0.12f, -MathHelper.PiOver2, G(Sh, 0.68f));
            Tr(p, X(0.30f), Y(0.835f), R * 0.39f, R * 0.12f, MathHelper.PiOver2, G(Sh, 0.68f));
            var hx = new[] { (-0.24f, 0.64f), (0.24f, 0.64f), (0.36f, 0.835f), (0.24f, 1.03f), (-0.24f, 1.03f), (-0.36f, 0.835f) };
            for (int i = 0; i < 6; i++)
            {
                var q = hx[i]; var r = hx[(i + 1) % 6];
                p.Line(X(q.Item1), Y(q.Item2), X(r.Item1), Y(r.Item2), 2, G(ShL, 0.95f));
            }
            // the window, a lighter core in it, and struts from it to the corners
            p.Rect(X(-0.14f), Math.Min(Y(0.71f), Y(0.95f)), R * 0.28f, R * 0.24f, A(Bg, 0.6f));
            p.Rect(X(-0.08f), Math.Min(Y(0.76f), Y(0.90f)), R * 0.16f, R * 0.14f, G(ShL, 0.55f));
            p.Box(X(-0.14f), Math.Min(Y(0.71f), Y(0.95f)), X(0.14f), Math.Max(Y(0.71f), Y(0.95f)), 1.5f, G(ShL, 0.85f));
            p.Line(X(-0.14f), Y(0.71f), X(-0.24f), Y(0.64f), 1.5f, G(ShL, 0.7f)); p.Line(X(0.14f), Y(0.71f), X(0.24f), Y(0.64f), 1.5f, G(ShL, 0.7f));
            p.Line(X(-0.14f), Y(0.95f), X(-0.24f), Y(1.03f), 1.5f, G(ShL, 0.7f)); p.Line(X(0.14f), Y(0.95f), X(0.24f), Y(1.03f), 1.5f, G(ShL, 0.7f));
            p.Line(X(0), Y(0.95f), X(0), Y(1.03f), R * 0.03f, G(ShL, 0.8f));
            Sq(p, X(-0.31f), Y(0.70f), R * 0.05f, on ? Grn : G(GrnD, 0.8f));
            Sq(p, X(0.31f), Y(0.70f), R * 0.05f, on ? Grn : G(GrnD, 0.8f));
            // the crossbar with its green blocks and the spikes under it
            p.Rect(X(-0.44f), Math.Min(Y(0.575f), Y(0.625f)), R * 0.88f, R * 0.05f, G(Sh, 0.6f));
            p.Line(X(-0.44f), Y(0.575f), X(0.44f), Y(0.575f), 1.5f, G(ShL, 0.9f));
            p.Line(X(-0.44f), Y(0.625f), X(0.44f), Y(0.625f), 1.5f, G(ShL, 0.9f));
            foreach (float u in new[] { -0.41f, -0.22f, 0.22f, 0.41f }) Sq(p, X(u), Y(0.60f), R * 0.065f, on ? Grn : G(GrnD, 0.8f));
            foreach (float u in new[] { -0.32f, -0.10f, 0.10f, 0.32f })
                Tr(p, X(u), Y(0.53f), R * 0.03f, R * 0.08f, s < 0 ? MathHelper.Pi : 0, making ? Spk : G(GrnD, 0.9f));
            // the V bracket down to the port, and the inner bar
            p.Line(X(-0.17f), Y(0.575f), X(0), Y(0.46f), R * 0.022f, G(ShL, 0.9f));
            p.Line(X(0.17f), Y(0.575f), X(0), Y(0.46f), R * 0.022f, G(ShL, 0.9f));
            p.Line(X(0), Y(0.575f), X(0), Y(0.46f), R * 0.03f, G(ShL, 0.8f));
            p.Rect(X(-0.21f), Math.Min(Y(0.415f), Y(0.445f)), R * 0.42f, R * 0.03f, G(Sh, 0.75f));
            Sq(p, X(-0.21f), Y(0.43f), R * 0.05f, making ? Grn : G(GrnD, 0.8f));
            Sq(p, X(0.21f), Y(0.43f), R * 0.05f, making ? Grn : G(GrnD, 0.8f));
            bool hotPort = pulse >= 0 && Math.Abs(0.45 - pulse) < 0.15;
            p.Dot(X(0), Y(0.43f), R * 0.04f, hotPort ? Color.White : G(ShL, 0.95f));
            p.Dot(X(0), Y(0.43f), R * 0.024f, Bg);
            p.Dot(X(0), Y(0.43f), R * 0.012f, G(ShL, 0.95f));
        }

        // ---- the injector pods: one quadrant, mirrored both ways
        foreach (var (u, v, size) in Pods)
            foreach (int sx in u == 0 ? new[] { 1 } : new[] { -1, 1 })
                foreach (int sy in v == 0 ? new[] { 1 } : new[] { -1, 1 })
                {
                    float px = cx + sx * u * R, py = cy + sy * v * R, r = size * R;
                    float dist = (float)Math.Sqrt(u * u + v * v) / 0.66f;
                    bool hot = pulse >= 0 && Math.Abs(dist - pulse) < 0.16;
                    Color c = hot ? Color.White : making ? ShL : G(Sh, 0.8f);
                    p.Dot(px, py, r * 1.6f, A(Sh, hot ? 0.3f : 0.1f * glow));
                    if (u > 0) Tr(p, px - sx * r * 1.15f, py, r * 0.9f, r * 0.9f, sx > 0 ? -MathHelper.PiOver2 : MathHelper.PiOver2, A(c, 0.85f));
                    p.Dot(px, py - r * 1.05f, r * 0.32f, A(c, 0.8f));
                    p.Dot(px, py, r, c);
                    p.Dot(px, py, r * 0.62f, Deep);
                    p.Dot(px, py, r * 0.32f, c);
                }

        // ---- the readout in the corners
        T(p, "R" + Math.Max(0, P.Reactors).ToString(C) + "  " + Orange.MW(P.ReacMW), x0 + 16, y0 + 20, 12, Cy, Align.Left, true);
        T(p, "MAX " + Orange.MW(P.ReacMax), x1 - 16, y0 + 20, 12, Gry, Align.Right, true);
        T(p, "LOAD " + Orange.Pct(P.ReacLoad), x0 + 16, y1 - 20, 12, load > 0.88f ? Red : Cy, Align.Left, true);
        T(p, P.ReactorsOn + " OF " + P.Reactors + " ON", x1 - 16, y1 - 20, 12, Gry, Align.Right, true);
    }

    /// <summary>Pods in the top-right quadrant (x right, y down; units of R) with their size; mirrored into the rest.</summary>
    private static readonly (float U, float V, float Size)[] Pods =
    {
        (0, 0, 0.034f), (0.14f, 0, 0.018f), (0.27f, 0, 0.02f), (0.44f, 0, 0.03f), (0.62f, 0, 0.026f),
        (0, 0.16f, 0.018f), (0.23f, 0.16f, 0.02f), (0.45f, 0.17f, 0.02f), (0.64f, 0.18f, 0.03f),
        (0.36f, 0.30f, 0.028f), (0.47f, 0.34f, 0.03f), (0.60f, 0.32f, 0.022f), (0.13f, 0.30f, 0.016f),
        (0.52f, 0.50f, 0.024f), (0.36f, 0.45f, 0.018f),
    };

    private static float Ang(int i, int n) => MathHelper.ToRadians(-90f + i * 360f / n);
    /// <summary>False where the injector housings cover the cage (round the top and the bottom).</summary>
    private static bool Open(int i, int n)
    {
        float deg = ((i * 360f / n) % 180f + 180f) % 180f;
        return deg > 22f && deg < 158f;
    }
    private static float Cos(float a) => (float)Math.Cos(a);
    private static float Sin(float a) => (float)Math.Sin(a);
}
