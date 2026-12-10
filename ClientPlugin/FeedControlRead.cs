using System;
using System.Collections.Generic;
using Sandbox.Game.Entities;
using Sandbox.ModAPI.Ingame;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Reading the mass-feed slate: the drives, water and burn from DriveStatus (cached there), the water tanks from its
/// block list, and Damage Control's picture with the drives' cells marked. Read only.
/// </summary>
internal static partial class FeedControl
{
    internal static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();
    private static readonly List<Vector3I> cells = new List<Vector3I>();

    public static Data Read(MyCubeGrid grid)
    {
        if (!ships.TryGetValue(grid.EntityId, out var d))
        {
            if (ships.Count > 16) ships.Clear();
            ships[grid.EntityId] = d = new Data();
        }
        double now = Now;
        if (now - d.ReadAt < 0.5) return d;
        d.ReadAt = now;
        d.Ship = grid.DisplayName ?? "";
        var s = DriveStatus.Read(grid);
        d.Water = s.Water; d.O2 = s.O2; d.Thr = s.Thr; d.Integ = s.Integ;
        d.WaterL = s.WaterL; d.Burn = double.IsNaN(s.Burn) ? 0 : s.Burn;
        d.Prop = s.Prop; d.Electric = s.Electric;
        if (s.Electric)
        {
            // electric drives: the batteries are the store and the power drawn is the burn (endurance = MJ / MW)
            d.Prop = "BAT";
            d.Water = s.StoredMax > 0 ? s.Stored / s.StoredMax : float.NaN;
            d.WaterL = s.Stored * 3600.0;
            d.Burn = s.Draw;
        }
        d.DriveCount = s.DriveCount; d.DrivesLit = s.DrivesLit; d.DrivesOn = s.DrivesOn;
        d.Damaged = s.DrivesDamaged; d.OffAxis = s.DrivesOffAxis;

        // a lead per drive panel
        d.Drives.Clear();
        foreach (var dr in s.Drives)
            d.Drives.Add(new Leaf
            {
                Label = dr.Title + (string.IsNullOrEmpty(dr.Model) ? "" : "  " + dr.Model),
                Sub = dr.Integ < 0.999f ? "DMG " + Math.Round(dr.Integ * 100).ToString(C) + "%" : !dr.Aligned ? "OFF AXIS" : dr.On == 0 ? "OFF" : dr.Lit > 0 ? Math.Round(dr.Thr * 100).ToString(C) + "%" : "IDLE",
                V = dr.Thr,
                State = dr.Integ < 0.999f || !dr.Aligned ? 3 : dr.On == 0 ? 0 : dr.Lit > 0 ? 1 : 0,
            });

        // a lead per water tank, and the drives' cells for the picture
        d.TankLeaves.Clear(); d.Marks.Clear(); cells.Clear();
        d.Tanks = d.Stock = 0;
        foreach (var b in s.Blocks)
        {
            if (b == null || b.Closed) continue;
            if (b is IMyGasTank tank && DriveStatus.IsProp(s, b))
            {
                d.Tanks++;
                if (tank.Stockpile) d.Stock++;
                float fill = (float)tank.FilledRatio;
                bool bad = !b.IsFunctional;
                d.TankLeaves.Add(new Leaf
                {
                    Label = tank.CustomName ?? "TANK",
                    Sub = bad ? "DMG" : !tank.Enabled ? "OFF" : Pct(fill) + (tank.Stockpile ? " STOCK" : ""),
                    V = fill,
                    State = bad ? 3 : !tank.Enabled ? 0 : tank.Stockpile || fill < 0.1f ? 2 : 1,
                });
            }
            else if (b is IMyThrust thr && cells.Count < 32 && DriveStatus.IsDrive(b))
            {
                cells.Add(b.Min); cells.Add(b.Max);
                bool hurt = b.SlimBlock != null && b.SlimBlock.MaxIntegrity > 0 && b.SlimBlock.Integrity < b.SlimBlock.MaxIntegrity * 0.999f;
                d.Marks.Add((thr.CurrentThrust > 1, hurt || !b.IsFunctional));
            }
        }
        d.TankLeaves.Sort((a, b) => string.CompareOrdinal(a.Label, b.Label));
        d.Pic = ShipPicRead.Get(grid, "feed", 456f / 352f, cells, out d.PicWhy);
        return d;
    }
}
