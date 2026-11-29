using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox.Game.Entities;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI.Ingame;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;

namespace ProtogenVirtualDisplays;

/// <summary>Reading the power distribution screen's numbers: the block list every 5 s, the sums every second.</summary>
internal static partial class PowerGrid
{
    private sealed class Cache
    {
        public readonly Data D = new Data();
        public readonly List<MyCubeBlock> Blocks = new List<MyCubeBlock>();
    }

    private static readonly Dictionary<long, Cache> ships = new Dictionary<long, Cache>();
    private static readonly List<Vector3I> cells = new List<Vector3I>();

    /// <summary>The picture area's shape on the screen (width / height).</summary>
    private const float PicAspect = 250f / 588f;

    public static Data Read(MyCubeGrid grid)
    {
        if (!ships.TryGetValue(grid.EntityId, out var s))
        {
            if (ships.Count > 16) ships.Clear();
            ships[grid.EntityId] = s = new Cache();
        }
        var d = s.D;
        double now = Now;
        if (now - d.ListsAt > 5)
        {
            d.ListsAt = now;
            s.Blocks.Clear();
            try
            {
                foreach (var g in MyCubeGridGroups.Static.Mechanical.GetGroup(grid)?.Nodes.Select(n => n.NodeData) ?? new[] { grid })
                    foreach (var b in g.GetFatBlocks()) s.Blocks.Add(b);
            }
            catch (Exception e) { Plugin.Log.Throttled("power grid: block list failed: " + e.Message); }
            d.ReadAt = -100;
        }
        if (now - d.ReadAt > 1)
        {
            d.ReadAt = now;
            try { Sum(d, s.Blocks, grid); }
            catch (Exception e) { Plugin.Log.Throttled("power grid: reading the ship failed: " + e.Message); }
            cells.Clear();
            foreach (var pl in d.Places) { cells.Add(new Vector3I(pl.Cells[0], pl.Cells[1], pl.Cells[2])); cells.Add(new Vector3I(pl.Cells[3], pl.Cells[4], pl.Cells[5])); }
            d.Pic = ShipPicRead.Get(grid, "power", PicAspect, new List<Vector3I>(cells), out d.PicWhy);
        }
        return d;
    }

    /// <summary>Which knob a block's draw goes on: 0 drives, 1 RCS, 2 life support, 3 the rest.</summary>
    private static int UseOf(MyCubeBlock b)
    {
        if (b is IMyThrust) return DriveStatus.IsDrive(b) ? 0 : 1;
        if (b is IMyGyro) return 1;
        if (b is SpaceEngineers.Game.ModAPI.Ingame.IMyAirVent || b is IMyGasGenerator || b is IMyGasTank || b is SpaceEngineers.Game.ModAPI.Ingame.IMyMedicalRoom
            || b is SpaceEngineers.Game.ModAPI.Ingame.IMyOxygenFarm) return 2;
        return 3;
    }

    private static void Sum(Data d, List<MyCubeBlock> blocks, MyCubeGrid grid)
    {
        d.Ship = grid.DisplayName ?? "";
        DriveStatus.Read(grid);      // the main drives (SDX2's fusion drives, else the forward thrusters)
        d.ReacMW = d.ReacMax = d.BatIn = d.BatOut = d.Stored = d.StoredMax = d.SolarMW = d.SolarMax = d.OtherMW = d.Out = d.OutMax = 0;
        d.Reactors = d.ReactorsOn = d.Batteries = d.Solars = d.Drives = d.DrivesLit = 0;
        for (int i = 0; i < 4; i++) d.Use[i] = 0;
        int auto = 0, recharge = 0, discharge = 0;
        var reactors = new List<(MyCubeBlock B, float Out, float Max)>();
        var bats = new List<(MyCubeBlock B, float Charge)>();
        MyCubeBlock solarBig = null; float solarBest = -1;
        Vector3I dMin = new Vector3I(int.MaxValue), dMax = new Vector3I(int.MinValue);
        foreach (var b in blocks)
        {
            if (b == null || b.Closed) continue;
            bool own = b.CubeGrid == grid;
            if (b is IMyThrust th && DriveStatus.IsDrive(b))
            {
                d.Drives++;
                if (th.IsWorking) d.DrivesLit++;
                if (own) { dMin = Vector3I.Min(dMin, b.Min); dMax = Vector3I.Max(dMax, b.Max); }
            }
            if (!b.IsFunctional) continue;
            if (b is IMyPowerProducer pp)
            {
                d.Out += pp.CurrentOutput;
                bool solar = b is SpaceEngineers.Game.ModAPI.Ingame.IMySolarPanel;
                if (pp.Enabled || solar) d.OutMax += pp.MaxOutput;
                if (b is IMyReactor)
                {
                    d.Reactors++;
                    if (pp.IsWorking) d.ReactorsOn++;
                    d.ReacMW += pp.CurrentOutput;
                    if (pp.Enabled) d.ReacMax += pp.MaxOutput;
                    if (own) reactors.Add((b, pp.CurrentOutput, pp.MaxOutput));
                }
                else if (b is IMyBatteryBlock bat)
                {
                    d.Batteries++;
                    d.Stored += bat.CurrentStoredPower; d.StoredMax += bat.MaxStoredPower;
                    d.BatIn += bat.CurrentInput; d.BatOut += bat.CurrentOutput;
                    if (bat.ChargeMode == ChargeMode.Recharge) recharge++; else if (bat.ChargeMode == ChargeMode.Discharge) discharge++; else auto++;
                    if (own) bats.Add((b, bat.MaxStoredPower > 0 ? bat.CurrentStoredPower / bat.MaxStoredPower : 0));
                    continue;   // a battery's input is its charging, not a load
                }
                else if (solar)
                {
                    d.Solars++; d.SolarMW += pp.CurrentOutput; d.SolarMax += pp.MaxOutput;
                    if (own && pp.MaxOutput > solarBest) { solarBest = pp.MaxOutput; solarBig = b; }
                }
                else d.OtherMW += pp.CurrentOutput;
            }
            var sink = b.Components.Get<MyResourceSinkComponent>();
            if (sink != null)
            {
                float use;
                try { use = sink.CurrentInputByType(MyResourceDistributorComponent.ElectricityId); } catch { use = 0; }
                if (use > 0) d.Use[UseOf(b)] += use;
            }
        }
        d.BatMode = d.Batteries == 0 ? "" : recharge == 0 && discharge == 0 ? "AUTO" : auto == 0 && discharge == 0 ? "RECHARGE" : auto == 0 && recharge == 0 ? "DISCHARGE" : "MIXED";

        // the places to mark: each reactor (up to four), the batteries in up to four groups, the biggest solar panel, the drives
        d.Places.Clear();
        reactors.Sort((a, b) => b.Max.CompareTo(a.Max));
        for (int i = 0; i < reactors.Count && i < 4; i++)
        {
            var r = reactors[i];
            float f = r.Max > 0 ? r.Out / r.Max : 0;
            d.Places.Add(new Place { Code = "R" + (i + 1), Label = "REACTOR", Sub = Orange.MW(r.Out), Kind = 0, Hot = f > 0.88f, Lit = r.Out > 0, Cells = Box(r.B.Min, r.B.Max) });
        }
        int groups = Math.Min(4, bats.Count);
        for (int gi = 0; gi < groups; gi++)
        {
            int a = gi * bats.Count / groups, z = (gi + 1) * bats.Count / groups;
            Vector3I mn = new Vector3I(int.MaxValue), mx = new Vector3I(int.MinValue);
            float c = 0;
            for (int k = a; k < z; k++) { c += bats[k].Charge; mn = Vector3I.Min(mn, bats[k].B.Min); mx = Vector3I.Max(mx, bats[k].B.Max); }
            c /= Math.Max(1, z - a);
            d.Places.Add(new Place { Code = "B" + (gi + 1), Label = z - a > 1 ? "BATTERIES" : "BATTERY", Sub = Orange.Pct(c), Kind = 1, Hot = c < 0.1f, Cells = Box(mn, mx) });
        }
        if (solarBig != null)
            d.Places.Add(new Place { Code = "S1", Label = "SOLAR", Sub = Orange.MW(d.SolarMW), Kind = 2, Lit = d.SolarMW > 0.0005, Cells = Box(solarBig.Min, solarBig.Max) });
        if (dMin.X != int.MaxValue)
            d.Places.Add(new Place { Code = "D1", Label = "DRIVES", Sub = Orange.MW(d.Use[0]), Kind = 3, Lit = d.DrivesLit > 0, Cells = Box(dMin, dMax) });
    }

    private static int[] Box(Vector3I a, Vector3I b) => new[] { a.X, a.Y, a.Z, b.X, b.Y, b.Z };
}
