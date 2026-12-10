using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Cube;

namespace ProtogenVirtualDisplays;

/// <summary>
/// One list of a ship's blocks (its grid and everything joined to it mechanically) shared by the screens that read the whole
/// ship, so each doesn't copy the grids' blocks on its own. Refreshed when it is older than a few seconds; readers hold the
/// list itself, which is refilled in place.
/// </summary>
internal static class ShipBlocks
{
    private const double MaxAge = 4;
    internal static readonly Dictionary<long, Entry> ships = new Dictionary<long, Entry>();
    private static readonly Stopwatch clock = Stopwatch.StartNew();

    internal sealed class Entry
    {
        public double At = -100;
        public readonly List<MyCubeBlock> Blocks = new List<MyCubeBlock>();
    }

    public static List<MyCubeBlock> Of(MyCubeGrid grid)
    {
        if (!ships.TryGetValue(grid.EntityId, out var e))
        {
            if (ships.Count > 16) ships.Clear();
            ships[grid.EntityId] = e = new Entry();
        }
        double now = clock.Elapsed.TotalSeconds;
        if (now - e.At > MaxAge)
        {
            e.At = now;
            e.Blocks.Clear();
            try
            {
                foreach (var g in MyCubeGridGroups.Static.Mechanical.GetGroup(grid)?.Nodes.Select(n => n.NodeData) ?? new[] { grid })
                    foreach (var b in g.GetFatBlocks()) e.Blocks.Add(b);
            }
            catch (Exception x) { Plugin.Log.Throttled("ship block list failed: " + x.Message); }
        }
        return e.Blocks;
    }
}
