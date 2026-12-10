using System;
using System.Collections.Generic;
using Sandbox.Game.Entities;
using static ProtogenVirtualDisplays.ReactorApp;

namespace ProtogenVirtualDisplays;

/// <summary>Reading the master control screen: the drive and power numbers (cached there), a trace sample every second.</summary>
internal static partial class MasterControl
{
    internal static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();

    public static Data Read(MyCubeGrid grid)
    {
        if (!ships.TryGetValue(grid.EntityId, out var d))
        {
            if (ships.Count > 16) ships.Clear();
            ships[grid.EntityId] = d = new Data();
        }
        d.D = DriveStatus.Read(grid);
        d.P = PowerGrid.Read(grid);
        double now = Now;
        if (now - d.ReadAt < 1) return d;
        d.ReadAt = now;
        d.Ship = grid.DisplayName ?? "";
        d.Out.Add((float)d.P.ReacMW);
        d.Load.Add(d.P.Load * 100);
        d.Flow.Add((float)(d.P.BatOut - d.P.BatIn));
        d.Thr.Add(d.D.Thr * 100);
        if (d.Samples < 60) d.Samples++;
        return d;
    }
}
