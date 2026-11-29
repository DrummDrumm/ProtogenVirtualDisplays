using System;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The reactor hologram: the round part of an SDX2 military fusion reactor (its panelled sphere, the octagonal belt
/// below the middle, the hub on top and the ring of injector nozzles) as a cyan wireframe turning above a projector.
/// The core glows and the nozzles' beams fire with the reactors' output, and the sphere turns faster; it fills from the
/// bottom with the fuel aboard. Output, load, battery and fuel time sit round it with leader lines, and the state of
/// the reactors underneath. Amber when the fuel runs low, dim and still when the reactors are off.
/// </summary>
internal static class ReactorHolo
{
    private static readonly Color Back = new Color(4, 9, 15), Holo = new Color(90, 220, 255), Hot = new Color(215, 250, 255);
    private static readonly Color Amber = new Color(255, 172, 60), Warn = new Color(255, 96, 74), Dim = new Color(46, 92, 112);
    private static readonly Color Text = new Color(170, 236, 255), Label = new Color(84, 150, 176);

    // the view: looking down on the sphere a little
    private const float Tilt = 0.36f;
    private static readonly float CosT = (float)Math.Cos(Tilt), SinT = (float)Math.Sin(Tilt);

    private struct P { public float X, Y, Z; }

    /// <summary>Draws the hologram into W x H (pixels) at t seconds.</summary>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t, bool background)
    {
        var lv = new Levels(d);
        float u = Math.Min(W, H), m = Math.Max(2, u * 0.035f);
        bool on = d.ReactorsOn > 0;
        Color col = !on ? Dim : lv.LowFuel ? Amber : Holo;
        // a hologram's faint flicker
        float g = on ? 0.9f + 0.1f * (float)(Math.Sin(t * 13.1) * Math.Sin(t * 7.3)) : 0.75f;
        if (background) p.Rect(x0, y0, W, H, Back);

        // title
        float th = Math.Max(10, H * 0.075f), tpx = Math.Min(th * 0.62f, W / 13f);
        p.Text("REACTOR", x0 + m, y0 + (th - tpx) / 2 + m * 0.3f, tpx, Text, Align.Left, false);
        string right = d.Reactors == 0 ? "NO REACTORS" : d.ReactorsOn + "/" + d.Reactors + " ONLINE";
        p.Text(right, x0 + W - m, y0 + (th - tpx * 0.8f) / 2 + m * 0.3f, tpx * 0.8f, d.ReactorsOn < d.Reactors ? Amber : Label, Align.Right, true);
        p.Rect(x0 + m, y0 + th + m * 0.3f, W - 2 * m, Math.Max(1, u / 300), A(col, 0.35f));

        float top = y0 + th + m, bodyH = H - th - 2 * m;
        bool wide = W >= H * 1.25f;
        float cx, cy, R;
        RectangleF[] boxes = new RectangleF[4];   // output, load (left), fuel, battery (right)
        if (wide)
        {
            float colW = W * 0.25f;
            R = Math.Min(bodyH / 3.2f, (W - 2 * colW - 4 * m) / 2.5f);
            cx = x0 + W / 2; cy = top + R * 1.4f;
            float bh = (bodyH - m) / 2;
            boxes[0] = new RectangleF(x0 + m, top, colW, bh);
            boxes[1] = new RectangleF(x0 + m, top + bh + m, colW, bh);
            boxes[2] = new RectangleF(x0 + W - m - colW, top, colW, bh);
            boxes[3] = new RectangleF(x0 + W - m - colW, top + bh + m, colW, bh);
        }
        else
        {
            float holoH = bodyH * 0.62f;
            R = Math.Min(holoH / 3.2f, W * 0.36f);
            cx = x0 + W / 2; cy = top + R * 1.4f;
            float by = top + holoH + m, bh = (bodyH - holoH - 2 * m) / 2, bw = (W - 3 * m) / 2;
            boxes[0] = new RectangleF(x0 + m, by, bw, bh);
            boxes[1] = new RectangleF(x0 + m, by + bh + m, bw, bh);
            boxes[2] = new RectangleF(x0 + 2 * m + bw, by, bw, bh);
            boxes[3] = new RectangleF(x0 + 2 * m + bw, by + bh + m, bw, bh);
        }
        if (R < 6) return;

        // ---- projector and beam
        float ey = cy + R * 1.3f * CosT;
        p.Ellipse(cx, ey, R * 0.95f, R * 0.95f * SinT * 1.1f, A(col, 0.06f * g));
        p.Ellipse(cx, ey, R * 0.6f, R * 0.6f * SinT, A(col, 0.18f * g));
        p.Ellipse(cx, ey, R * 0.32f, R * 0.32f * SinT, A(Hot, 0.5f * g));
        float th1 = Math.Max(1, R * 0.012f);
        p.Line(cx - R * 0.6f, ey, cx - R * 0.98f, cy + R * 0.1f, th1, A(col, 0.12f * g));
        p.Line(cx + R * 0.6f, ey, cx + R * 0.98f, cy + R * 0.1f, th1, A(col, 0.12f * g));

        // ---- fuel: the sphere fills from the bottom with faint rows, the fuel's surface a bright ring
        float fuelY = -1 + 2 * lv.Fuel;
        for (float y = -0.95f; y < fuelY && y < 0.97f; y += 0.075f)
        {
            float hw = R * (float)Math.Sqrt(Math.Max(0, 1 - y * y));
            float sy = cy - R * y * CosT;
            p.Rect(cx - hw, sy - th1 * 0.6f, 2 * hw, th1 * 1.2f, A(col, 0.13f * g));
        }

        double spin = on ? t * (0.12 + 0.5 * lv.Out) : 0.4;
        float lineW = Math.Max(1, R * 0.011f);

        // ---- the panel rows (latitudes), and the fuel surface
        float[] lats = { 72, 58, 44, 30, 16, 3, -34, -47, -60, -73 };
        foreach (float lat in lats) Ring(p, cx, cy, R, lat * MathHelper.Pi / 180, 1f, spin, 26, lineW, col, 0.75f * g);
        if (lv.Fuel > 0.02f && lv.Fuel < 0.99f)
            Ring(p, cx, cy, R, (float)Math.Asin(MathHelper.Clamp(fuelY, -1, 1)), 1f, spin, 26, lineW * 1.6f, on ? Hot : col, 0.9f * g);

        // ---- the panel columns (meridians), from the bottom to the hub
        const int merN = 16;
        for (int i = 0; i < merN; i++)
        {
            double lon = i * Math.PI * 2 / merN;
            P prev = default;
            for (int k = 0; k <= 10; k++)
            {
                double lat = (-80 + k * 15.4) * Math.PI / 180;
                var q = Sphere(cx, cy, R, lat, lon + spin, 1);
                if (k > 0 && !(lat > -0.4 && lat < -0.05)) Seg(p, prev, q, lineW, col, 0.55f * g);   // the belt hides them
                prev = q;
            }
        }

        // ---- the belt: an octagon just below the middle, standing proud of the sphere
        float beltA = -0.10f, beltB = -0.38f, beltR = 1.07f;
        var a = new P[8]; var b = new P[8];
        for (int i = 0; i < 8; i++)
        {
            double lon = (i + 0.5) * Math.PI / 4 + spin;
            a[i] = Sphere(cx, cy, R, beltA, lon, beltR);
            b[i] = Sphere(cx, cy, R, beltB, lon, beltR);
        }
        for (int i = 0; i < 8; i++)
        {
            int j = (i + 1) % 8;
            Seg(p, a[i], a[j], lineW * 2.2f, col, 1f * g);
            Seg(p, b[i], b[j], lineW * 2.2f, col, 1f * g);
            Seg(p, a[i], b[i], lineW * 1.4f, col, 0.9f * g);
        }

        // ---- the core: a glow that grows and pulses with the output, and the injectors' beams into it
        if (on)
        {
            float pulse = 1 + 0.1f * (float)Math.Sin(t * (3 + 8 * lv.Out));
            float cr = R * (0.1f + 0.12f * lv.Out) * pulse;
            p.Dot(cx, cy, cr * 2.6f, A(col, 0.08f * g));
            p.Dot(cx, cy, cr * 1.6f, A(col, 0.25f * g));
            p.Dot(cx, cy, cr, A(Hot, 0.95f * g));
        }
        else p.Dot(cx, cy, R * 0.06f, A(Dim, 0.6f));

        // ---- injector nozzles round the top, firing into the core
        for (int i = 0; i < 8; i++)
        {
            double lon = i * Math.PI / 4 + spin + Math.PI / 8;
            var n0 = Sphere(cx, cy, R, 0.95, lon, 1);
            var n1 = Sphere(cx, cy, R, 0.95, lon, 1.16f);
            Seg(p, n0, n1, lineW * 2.6f, col, 0.95f * g);
            if (on && lv.Out > 0.01f)
            {
                float fire = 0.5f + 0.5f * (float)Math.Sin(t * (6 + 10 * lv.Out) + i * 1.9);
                p.Line(n0.X, n0.Y, cx, cy, lineW * 0.8f, A(Hot, (0.08f + 0.3f * lv.Out) * fire * g));
            }
        }

        // ---- the hub on top: a collar and a cap
        var hub0 = new P[6]; var hub1 = new P[6];
        for (int i = 0; i < 6; i++)
        {
            double lon = i * Math.PI / 3 + spin;
            hub0[i] = Raw(cx, cy, R, 0.2 * Math.Sin(lon), 0.98, 0.2 * Math.Cos(lon));
            hub1[i] = Raw(cx, cy, R, 0.13 * Math.Sin(lon), 1.13, 0.13 * Math.Cos(lon));
        }
        for (int i = 0; i < 6; i++)
        {
            int j = (i + 1) % 6;
            Seg(p, hub0[i], hub0[j], lineW * 1.5f, col, 0.9f * g);
            Seg(p, hub1[i], hub1[j], lineW * 1.5f, col, 0.9f * g);
            Seg(p, hub0[i], hub1[i], lineW, col, 0.7f * g);
        }

        // ---- a scan band running down the hologram
        double scan = (t * 0.3) % 1.0;
        float sy0 = cy - R + (float)scan * 2 * R, rel = (sy0 - cy) / R;
        float shw = R * (float)Math.Sqrt(Math.Max(0, 1 - rel * rel));
        p.Rect(cx - shw, sy0 - R * 0.025f, 2 * shw, R * 0.05f, A(col, 0.1f * g));

        // ---- reactor lamps over the hub
        int n = d.Lamps.Count;
        float lr = Math.Max(1.5f, R * 0.035f), ly = cy - R * 1.3f;
        for (int i = 0; i < n; i++)
        {
            float lx = cx + (i - (n - 1) / 2f) * lr * 3.2f;
            int s = d.Lamps[i];
            Color c = s == 2 ? Hot : s == 1 ? Amber : Dim;
            if (s == 2) p.Dot(lx, ly, lr * 1.8f, A(col, 0.25f * g));
            p.Dot(lx, ly, lr, c);
        }

        // ---- the state, under the projector
        string state = d.Reactors == 0 ? "NO REACTORS" : !on ? (d.Capacity <= 0.0001 ? "NO FUEL" : "REACTORS OFF")
                     : lv.Overload ? "OVERLOAD" : lv.LowFuel ? "FUEL LOW" : d.Out < 0.0001 ? "IDLE" : "CONFINEMENT STABLE";
        bool bad = d.Reactors == 0 || !on || lv.Overload || lv.LowFuel;
        float spx = Math.Min(R * 0.16f, W * 0.035f);
        bool blink = (t * 2) % 2 < 1.2;
        p.Text(state, cx, ey + R * 0.3f * SinT + R * 0.08f, spx, bad ? (blink ? Amber : A(Amber, 0.5f)) : Text, Align.Center, true);

        // ---- readouts round it, with leader lines to the sphere
        string fuelTime = d.Reactors == 0 ? "--" : !on ? "--" : d.Out < 0.0001 ? "IDLE" : Time(lv.Secs);
        Readout(p, boxes[0], "OUTPUT", d.Reactors > 0 ? Power(d.Out) : "--", lv.Out, (lv.Out * 100).ToString("0", C) + "%", col, false, true);
        Readout(p, boxes[1], "LOAD", Power(d.Load), lv.Load, (lv.Load * 100).ToString("0", C) + "%", col, lv.Overload, true);
        Readout(p, boxes[2], "FUEL", fuelTime, lv.Fuel, d.Pellets > 0 || d.Fuel > 0 ? ((int)(d.Pellets + d.Fuel)).ToString("#,0", C) + " ITEMS" : "EMPTY", col, lv.LowFuel, false);
        Readout(p, boxes[3], "BATTERY", d.BatMax > 0 ? (lv.Bat * 100).ToString("0", C) + "%" : "--", lv.Bat, d.Batteries > 0 ? Power(d.BatOut - d.BatIn) + (d.BatIn > d.BatOut ? " IN" : " OUT") : "NONE", col, lv.LowBat, false);
        if (wide)
        {
            Leader(p, boxes[0], true, cx - R * 0.72f, cy - R * 0.5f, col, lineW, g);
            Leader(p, boxes[1], true, cx - R * 1.07f, cy + R * 0.25f * CosT, col, lineW, g);
            Leader(p, boxes[2], false, cx + R * 0.45f, cy + R * 0.35f, col, lineW, g);
            Leader(p, boxes[3], false, cx + R * 0.9f, cy - R * 0.45f, col, lineW, g);
        }
    }

    /// <summary>A point on the sphere (latitude, longitude; scale for things standing proud of it), seen from the view.</summary>
    private static P Sphere(float cx, float cy, float R, double lat, double lon, float scale)
    {
        double cl = Math.Cos(lat) * scale;
        return Raw(cx, cy, R, cl * Math.Sin(lon), Math.Sin(lat) * scale, cl * Math.Cos(lon));
    }

    /// <summary>A point in the sphere's space (radius 1, y up), seen from a little above.</summary>
    private static P Raw(float cx, float cy, float R, double x, double y, double z)
    {
        float y2 = (float)(y * CosT - z * SinT), z2 = (float)(z * CosT + y * SinT);
        return new P { X = cx + R * (float)x, Y = cy - R * y2, Z = z2 };
    }

    /// <summary>A wireframe line: bright on the near side, faint behind.</summary>
    private static void Seg(IPaint p, P a, P b, float w, Color col, float alpha)
    {
        float z = (a.Z + b.Z) / 2;
        float k = 0.2f + 0.8f * MathHelper.Clamp((z + 0.15f) / 0.5f, 0, 1);
        p.Line(a.X, a.Y, b.X, b.Y, w * (0.6f + 0.4f * k), A(col, alpha * k));
    }

    private static void Ring(IPaint p, float cx, float cy, float R, float lat, float scale, double spin, int n, float w, Color col, float alpha)
    {
        P prev = Sphere(cx, cy, R, lat, spin, scale);
        for (int i = 1; i <= n; i++)
        {
            var q = Sphere(cx, cy, R, lat, spin + i * Math.PI * 2 / n, scale);
            Seg(p, prev, q, w, col, alpha);
            prev = q;
        }
    }

    /// <summary>A readout: corner brackets, its name, the value, a segmented bar and a note under it.</summary>
    private static void Readout(IPaint p, RectangleF r, string label, string value, float frac, string note, Color col, bool warn, bool leftSide)
    {
        Color c = warn ? Amber : col;
        float k = Math.Min(r.Width / 5.5f, r.Height / 3.2f);   // the type size the box allows
        float cl = Math.Min(r.Width, r.Height) * 0.16f, ct = Math.Max(1, k * 0.06f);
        // corner brackets
        p.Rect(r.X, r.Y, cl, ct, A(c, 0.8f)); p.Rect(r.X, r.Y, ct, cl, A(c, 0.8f));
        p.Rect(r.Right - cl, r.Y, cl, ct, A(c, 0.8f)); p.Rect(r.Right - ct, r.Y, ct, cl, A(c, 0.8f));
        p.Rect(r.X, r.Bottom - ct, cl, ct, A(c, 0.8f)); p.Rect(r.X, r.Bottom - cl, ct, cl, A(c, 0.8f));
        p.Rect(r.Right - cl, r.Bottom - ct, cl, ct, A(c, 0.8f)); p.Rect(r.Right - ct, r.Bottom - cl, ct, cl, A(c, 0.8f));
        p.Rect(r.X, r.Y, r.Width, r.Height, A(c, 0.04f));

        float pad = Math.Max(2, k * 0.35f), x = r.X + pad, w = r.Width - 2 * pad;
        float lpx = k * 0.5f, vpx = Math.Min(k * 0.9f, w / Math.Max(5, value.Length) * 1.55f), npx = k * 0.42f;
        float gap = (r.Height - 2 * pad - lpx - vpx - npx - k * 0.22f) / 4;
        float y = r.Y + pad;
        p.Text(label, x, y, lpx, warn ? Amber : Label, Align.Left, false);
        y += lpx + gap;
        p.Text(value, x, y, vpx, warn ? Amber : Text, Align.Left, true);
        y += vpx + gap;
        // ten segments
        const int segs = 10;
        float sw = w / segs, bh = k * 0.22f;
        int lit = (int)Math.Round(MathHelper.Clamp(frac, 0, 1) * segs);
        for (int i = 0; i < segs; i++)
            p.Rect(x + i * sw + sw * 0.1f, y, sw * 0.8f, bh, i < lit ? A(c, 0.9f) : A(c, 0.15f));
        y += bh + gap;
        p.Text(note, x, y, npx, Label, Align.Left, true);
    }

    /// <summary>A leader line from a readout's inner edge to a point on the hologram, with a dot at its end.</summary>
    private static void Leader(IPaint p, RectangleF r, bool fromLeft, float tx, float ty, Color col, float w, float g)
    {
        float sx = fromLeft ? r.Right : r.X, sy = r.Y + r.Height * 0.3f;
        float kx = sx + (fromLeft ? 1 : -1) * r.Width * 0.12f;
        p.Line(sx, sy, kx, sy, w, A(col, 0.5f * g));
        p.Line(kx, sy, tx, ty, w, A(col, 0.5f * g));
        p.Dot(tx, ty, w * 2.2f, A(col, 0.9f * g));
    }
}
