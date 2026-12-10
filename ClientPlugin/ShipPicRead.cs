using System;
using System.Collections.Generic;
using Sandbox.Game.Entities;
using VRage;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Asks Damage Control (through VdApi.ShipPictures) for the ship's picture, at most once a second per screen kind and
/// grid, and turns its answer into a ShipPic. Why says what's missing when there's none.
/// </summary>
internal static class ShipPicRead
{
    internal sealed class Entry { public double At = -100; public ShipPic Pic; public string Why = ""; public int Cells = -1; }

    internal static readonly Dictionary<(long, string), Entry> cache = new Dictionary<(long, string), Entry>();

    public static ShipPic Get(MyCubeGrid grid, string key, float aspect, List<Vector3I> cells, out string why)
    {
        why = "";
        if (grid == null) return null;
        if (!cache.TryGetValue((grid.EntityId, key), out var e))
        {
            if (cache.Count > 24) cache.Clear();
            cache[(grid.EntityId, key)] = e = new Entry();
        }
        int n = cells?.Count ?? 0;
        if (ReactorApp.Now - e.At < 1 && e.Cells == n) { why = e.Why; return e.Pic; }
        e.At = ReactorApp.Now; e.Cells = n;
        e.Pic = null;
        var get = VdApi.ShipPictures;
        if (get == null) e.Why = "NEEDS PROTOGEN DAMAGE CONTROL";
        else
        {
            try
            {
                var r = get(grid, aspect, cells);
                if (r == null) e.Why = "DAMAGE CONTROL HAS NO PICTURE YET";
                else e.Pic = Convert(r);
            }
            catch (Exception ex) { Plugin.Log.Throttled("ship picture failed: " + ex.Message); e.Why = "PICTURE FAILED"; }
        }
        why = e.Why;
        return e.Pic;
    }

    private static ShipPic Convert(Dictionary<string, object> r)
    {
        var p = new ShipPic();
        if (r.TryGetValue("Hud", out var o) && o is string hud) p.Hud = hud;
        if (r.TryGetValue("Sprite", out o) && o is string lcd) p.Lcd = lcd;
        if (r.TryGetValue("Aspect", out o) && o is float a) p.Aspect = a;
        if (r.TryGetValue("Stamp", out o) && o is int st) p.Stamp = st;
        if (r.TryGetValue("Marks", out o) && o is List<Vector4> marks)
        {
            r.TryGetValue("MarkStates", out var so);
            var states = so as List<int>;
            for (int i = 0; i < marks.Count; i++)
                p.Marks.Add((marks[i].X, marks[i].Y, marks[i].Z, marks[i].W, states != null && i < states.Count ? states[i] : 2));
        }
        if (r.TryGetValue("Callouts", out o) && o is List<MyTuple<string, Vector4>> cs)
            foreach (var c in cs) p.Callouts.Add((c.Item1 ?? "", c.Item2.X, c.Item2.Y, c.Item2.Z, c.Item2.W));
        if (r.TryGetValue("Boxes", out o) && o is List<Vector4> boxes)
            foreach (var b in boxes) p.Boxes.Add((b.X, b.Y, b.Z, b.W));
        if (r.TryGetValue("Content", out o) && o is Vector4 cb && cb.Z > 0 && cb.W > 0) p.Content = (cb.X, cb.Y, cb.Z, cb.W);
        return p;
    }
}
