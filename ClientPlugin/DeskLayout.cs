using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ProtogenVirtualDisplays;

/// <summary>A virtual screen's shape: the game's own LCD shapes, and the camera feeds' 4:3.</summary>
internal enum ScreenShape { Square, Wide, Classic }

/// <summary>
/// One screen's place on a seat's layout grid. The grid is laid round your eyes in angle: a cell is <see cref="DeskLayout.Cell"/>
/// degrees, X counts right from straight ahead and Y counts down from level, so the grid's (0, 0) is straight ahead. A screen
/// covers <see cref="CellsW"/> x <see cref="CellsH"/> cells from (X, Y): its size step K times its shape (square 3x3, wide 6x3,
/// 4:3 4x3), so every shape keeps the game's own proportions and screens of any size can sit flush.
/// </summary>
internal struct ScreenPlace
{
    public int X, Y, K;
    public ScreenShape Shape;

    public ScreenPlace(int x, int y, int k, ScreenShape shape) { X = x; Y = y; K = k; Shape = shape; }

    public int CellsW => K * DeskLayout.ShapeW(Shape);
    public int CellsH => K * 3;
    /// <summary>Width over height: 1, 2 or 4/3.</summary>
    public float Aspect => DeskLayout.ShapeW(Shape) / 3f;

    /// <summary>The centre, in degrees from straight ahead (yaw right +, pitch up +).</summary>
    public float Yaw => (X + CellsW / 2f) * DeskLayout.Cell;
    public float Pitch => -(Y + CellsH / 2f) * DeskLayout.Cell;
    /// <summary>The angle it spans across and up, degrees.</summary>
    public float AngleW => CellsW * DeskLayout.Cell;
    public float AngleH => CellsH * DeskLayout.Cell;

    public bool Overlaps(ScreenPlace o) => X < o.X + o.CellsW && o.X < X + CellsW && Y < o.Y + o.CellsH && o.Y < Y + CellsH;
}

/// <summary>The layout grid: presets, fitting, finding room, and the saved text.</summary>
internal static class DeskLayout
{
    /// <summary>Degrees per grid cell.</summary>
    public const float Cell = 3f;
    /// <summary>The grid's reach: 34 cells each side (102°) and 20 up and down (60°).</summary>
    public const int MinX = -34, MaxX = 34, MinY = -20, MaxY = 20;
    public const int MinK = 1, MaxK = 6;

    public static int ShapeW(ScreenShape s) => s == ScreenShape.Square ? 3 : s == ScreenShape.Wide ? 6 : 4;

    public static string ShapeName(ScreenShape s) => s == ScreenShape.Square ? "Square 1:1" : s == ScreenShape.Wide ? "Wide 2:1" : "4:3";

    /// <summary>Inside the grid and over no other screen (index skip is the screen being moved, -1 for none).</summary>
    public static bool Fits(IList<ScreenPlace> list, ScreenPlace p, int skip)
    {
        if (p.K < MinK || p.K > MaxK || p.X < MinX || p.Y < MinY || p.X + p.CellsW > MaxX || p.Y + p.CellsH > MaxY) return false;
        for (int i = 0; i < list.Count; i++)
            if (i != skip && list[i].Overlaps(p)) return false;
        return true;
    }

    /// <summary>A free place for a new screen of this size and shape, as near straight ahead as there is; null when full.</summary>
    public static ScreenPlace? FreePlace(IList<ScreenPlace> list, int k, ScreenShape shape)
    {
        var probe = new ScreenPlace(0, 0, k, shape);
        ScreenPlace? best = null;
        double bestD = double.MaxValue;
        for (int y = MinY; y + probe.CellsH <= MaxY; y++)
            for (int x = MinX; x + probe.CellsW <= MaxX; x++)
            {
                var p = new ScreenPlace(x, y, k, shape);
                double d = p.Yaw * p.Yaw + 1.5 * p.Pitch * p.Pitch;
                if (d < bestD && Fits(list, p, -1)) { bestD = d; best = p; }
            }
        return best;
    }

    /// <summary>
    /// The two ready-made layouts, 4:3 screens 36° wide. Sides keeps the middle clear for flying: left, right, far left, far
    /// right, overhead, low centre (then wherever there's room). Centre: a row straight ahead, two rows of three for six.
    /// </summary>
    public static List<ScreenPlace> Preset(int n, bool centred)
    {
        n = Math.Max(1, Math.Min(Desk.Slots, n));
        const int k = 3;
        var list = new List<ScreenPlace>();
        if (!centred)
        {
            var sides = new[] { (-18, -5), (6, -5), (-30, -5), (18, -5), (-6, -14), (-6, 4) };
            foreach (var (x, y) in sides.Take(n)) list.Add(new ScreenPlace(x, y, k, ScreenShape.Classic));
        }
        else if (n == 6)
        {
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++) list.Add(new ScreenPlace(-18 + 12 * c, r == 0 ? -9 : 0, k, ScreenShape.Classic));
        }
        else
            for (int i = 0; i < Math.Min(n, 5); i++) list.Add(new ScreenPlace(-6 * Math.Min(n, 5) + 12 * i, -5, k, ScreenShape.Classic));
        while (list.Count < n)
        {
            var p = FreePlace(list, 2, ScreenShape.Classic);
            if (p == null) break;
            list.Add(p.Value);
        }
        return list;
    }

    /// <summary>"x.y.k.s" per screen (s: q square, w wide, c 4:3), split by '/'. Null when empty or unreadable.</summary>
    public static List<ScreenPlace> Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var list = new List<ScreenPlace>();
        foreach (var part in text.Split('/'))
        {
            var f = part.Split('.');
            if (f.Length < 3 || !int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) ||
                !int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y) ||
                !int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int k)) continue;
            var shape = f.Length >= 4 && f[3] == "q" ? ScreenShape.Square : f.Length >= 4 && f[3] == "w" ? ScreenShape.Wide : ScreenShape.Classic;
            var p = new ScreenPlace(x, y, Math.Max(MinK, Math.Min(MaxK, k)), shape);
            if (list.Count < Desk.Slots && Fits(list, p, -1)) list.Add(p);
        }
        return list.Count == 0 ? null : list;
    }

    public static string Format(IEnumerable<ScreenPlace> list) =>
        string.Join("/", list.Select(p => p.X.ToString(CultureInfo.InvariantCulture) + "." + p.Y.ToString(CultureInfo.InvariantCulture) + "." + p.K +
                                          "." + (p.Shape == ScreenShape.Square ? "q" : p.Shape == ScreenShape.Wide ? "w" : "c")));

    /// <summary>Where a screen hangs, in words: "ahead", "left 36°", "right 20°, up 15°".</summary>
    public static string Where(ScreenPlace p)
    {
        int yaw = (int)Math.Round(p.Yaw), pitch = (int)Math.Round(p.Pitch);
        string a = Math.Abs(yaw) < 6 ? "" : (yaw < 0 ? "left " : "right ") + Math.Abs(yaw) + "°";
        string b = Math.Abs(pitch) < 6 ? "" : (pitch < 0 ? "down " : "up ") + Math.Abs(pitch) + "°";
        return a.Length == 0 && b.Length == 0 ? "ahead" : a.Length == 0 ? b : b.Length == 0 ? a : a + ", " + b;
    }
}
