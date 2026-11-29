using System;
using System.Collections.Generic;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The hotbar along the bottom of the camera groups app: a numbered slot per group, the shown one lit, and a pip above
/// it for each camera in that group. More groups than fit the
/// screen's width (nine at most): the ones around the shown one, with arrows. Draws only.
/// </summary>
internal static class CamHotbar
{
    public const int Slots = 9;

    /// <summary>How much of the screen's foot the bar and its pips take.</summary>
    public static float Height(float w, float h) => Bar(w, h) * 1.45f;

    private static float Bar(float w, float h) => MathHelper.Clamp(Math.Min(h * 0.115f, w * 0.085f), 14, 90);

    /// <summary>What's at a point of the screen.</summary>
    public enum Kind { None, Group, Camera, Previous, Next }

    private static (float Bh, float Sw, float X0, float Y, int Shown, int First) Measure(float w, float h, int n, int current)
    {
        float bh = Bar(w, h), pad = Math.Max(2, w / 64);
        // as many as can each take a name of eight or so letters (three at least, nine at most)
        float least = Math.Max(7, bh * 0.36f) * 0.62f * 8.5f;
        int fit = MathHelper.Clamp((int)((w - 2 * pad - bh) / least), 3, Slots);
        int shown = Math.Min(fit, n);
        int first = Math.Max(0, Math.Min(n - shown, current - shown / 2));
        // the slots share the width as if there were up to five, so two groups don't make two huge slots
        float sw = (w - 2 * pad - (n > shown ? bh : 0)) / Math.Max(Math.Min(5, fit), shown);
        return (bh, sw, (w - sw * shown) / 2, h - pad - bh, shown, first);
    }

    /// <summary>The camera pips' row: their width, height, left edge and top.</summary>
    private static (float Pw, float Ph, float Px, float Py) Pips(float w, float h, float bh, float y, int cameras)
    {
        float pw = Math.Min(bh * 0.55f, (w - 2 * Math.Max(2, w / 64)) / cameras), ph = Math.Max(2, bh * 0.14f);
        return (pw, ph, (w - pw * cameras) / 2, y - ph * 2.4f);
    }

    /// <summary>The slot, arrow or camera pip at (x, y) on a w x h screen.</summary>
    public static (Kind Kind, int Index) HitTest(float w, float h, int groups, int current, int cameras, float x, float y)
    {
        if (groups == 0) return (Kind.None, 0);
        var m = Measure(w, h, groups, current);
        if (y >= m.Y)
        {
            if (m.First > 0 && x < m.X0 && x >= m.X0 - m.Bh) return (Kind.Previous, 0);
            float end = m.X0 + m.Sw * m.Shown;
            if (m.First + m.Shown < groups && x >= end && x < end + m.Bh) return (Kind.Next, 0);
            if (x >= m.X0 && x < end) return (Kind.Group, m.First + Math.Min(m.Shown - 1, (int)((x - m.X0) / m.Sw)));
        }
        else if (cameras > 1)
        {
            var (pw, ph, px, py) = Pips(w, h, m.Bh, m.Y, cameras);
            // the pips are thin: anywhere from a little above them down to the slots counts
            if (y >= py - ph * 2.5f && x >= px && x < px + pw * cameras) return (Kind.Camera, Math.Min(cameras - 1, (int)((x - px) / pw)));
        }
        return (Kind.None, 0);
    }

    public static void Draw(ReactorApp.IPaint p, float w, float h, IList<string> groups, int current, int cameras, int camera, Color main, Color text,
                            Kind hover = Kind.None, int hoverIndex = 0)
    {
        int n = groups.Count;
        if (n == 0) return;
        var (bh, sw, x0, y, shown, first) = Measure(w, h, n, current);
        Color A(Color c, float a) => new Color(c.R, c.G, c.B, (int)(255 * a));
        float gap = Math.Max(1, bh * 0.06f), th = Math.Max(1, bh * 0.05f);
        for (int i = 0; i < shown; i++)
        {
            int g = first + i;
            bool lit = g == current;
            float x = x0 + i * sw + gap / 2, sww = sw - gap;
            p.Rect(x, y, sww, bh, lit ? A(main, 0.85f) : A(Color.Black, 0.55f));
            if (!lit)
            {
                var edge = A(main, 0.5f);
                p.Rect(x, y, sww, th, edge); p.Rect(x, y + bh - th, sww, th, edge);
                p.Rect(x, y, th, bh, edge); p.Rect(x + sww - th, y, th, bh, edge);
            }
            if (hover == Kind.Group && hoverIndex == g) p.Rect(x, y, sww, bh, A(Color.White, 0.25f));
            var ink = lit ? Color.Black : A(text, 0.9f);
            float np = bh * 0.28f, tp = Math.Max(7, bh * 0.36f);
            p.Text((g + 1).ToString(), x + th * 2, y + th, np, lit ? Color.Black : main, Align.Left, true);
            p.Text(Clip(groups[g].ToUpperInvariant(), (int)((sww - 2 * th) / (tp * 0.62f))), x + sww / 2, y + bh - tp * 1.45f, tp, ink, Align.Center, true);
        }
        if (first > 0) p.Text("<", x0 - bh * 0.25f, y + bh * 0.2f, bh * 0.55f, hover == Kind.Previous ? Color.White : main, Align.Center, true);
        if (first + shown < n) p.Text(">", x0 + sw * shown + bh * 0.25f, y + bh * 0.2f, bh * 0.55f, hover == Kind.Next ? Color.White : main, Align.Center, true);

        // the shown group's cameras
        if (cameras > 1)
        {
            var (pw, ph, px, py) = Pips(w, h, bh, y, cameras);
            p.Rect(px - ph, py - ph * 0.7f, pw * cameras + 2 * ph, ph * 2.4f, A(Color.Black, 0.45f));
            for (int i = 0; i < cameras; i++)
                p.Rect(px + i * pw + pw * 0.12f, py, pw * 0.76f, ph, hover == Kind.Camera && i == hoverIndex ? Color.White : i == camera ? main : A(text, 0.35f));
        }
    }

    private static string Clip(string s, int n) => n <= 0 ? "" : s.Length <= n ? s : n < 2 ? s.Substring(0, n) : s.Substring(0, n - 1) + ".";
}
