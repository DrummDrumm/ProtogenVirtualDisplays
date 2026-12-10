using System;
using System.Collections.Generic;
using Sandbox.Game.Entities;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using static ProtogenVirtualDisplays.Orange;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Reading the hull console's numbers: drives and power from DriveStatus and PowerGrid, antennas from the comms
/// console, guns from the weapons screen (all cached there), the cargo hold every 5 s, the rest every second.
/// </summary>
internal static partial class HullConsole
{
    internal static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();
    private static readonly string[] GunShort = { "PDC", "RAIL", "TORP", "GUN" };
    private static readonly string[] LaserText = { "IDLE", "ROTATING", "SEARCHING", "CONNECTING", "LINK ESTABLISHED", "OUT OF RANGE" };

    /// <summary>The picture area's shape on the screen (width / height).</summary>
    private const float PicAspect = 296f / 564f;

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
        try
        {
            d.Ship = grid.DisplayName ?? "";
            d.Reac.Add(d.P.ReacLoad); d.Load.Add(d.P.Load); d.Thr.Add(d.D.Thr); d.Charge.Add(d.P.Charge);
            Drives(d);
            Comms(d, CommsConsole.Read(grid));
            Guns(d, WeaponStatus.Read(grid));
            if (now - d.SlowAt > 5) { d.SlowAt = now; Cargo(d); }
            Picture(d, grid);
        }
        catch (Exception e) { Plugin.Log.Throttled("hull console: reading the ship failed: " + e.Message); }
        return d;
    }

    private static void Drives(Data d)
    {
        d.DriveIds.Clear(); d.Drives.Clear();
        var D = d.D;
        for (int i = 0; i < D.Drives.Count && i < 2; i++)
        {
            var dr = D.Drives[i];
            string code = "D" + (i + 1);
            bool dmg = dr.Integ < 0.999f;
            d.DriveIds.Add((code, dr.Thr, D.HasWater, dr.Aligned, dmg, dr.Lit > 0));
            string st = dmg ? "DMG" : dr.On == 0 ? "OFF" : !dr.Aligned ? "AXIS" : dr.Lit > 0 && dr.Thr > 0.01f ? "BURN" : "OK";
            d.Drives.Add(new Ctrl
            {
                Key = code, V1 = Pct(dr.Thr), V2 = dr.Force > 0 ? Force(dr.Force) : "--", St = st, Bad = st == "DMG" || st == "OFF" || st == "AXIS",
                Lamps = L(dr.On > 0, dr.Lit > 0, dr.Aligned, !dmg, D.HasWater, dr.Thr > 0.01f),
            });
        }
    }

    private static string L(params bool[] b)
    {
        var c = new char[b.Length];
        for (int i = 0; i < b.Length; i++) c[i] = b[i] ? '1' : '0';
        return new string(c);
    }

    private static void Comms(Data d, CommsConsole.Data c)
    {
        d.Comms.Clear();
        foreach (var tx in c.Txs)
        {
            if (d.Comms.Count >= 3) break;
            var r = new Row { Title = tx.Code + " " + Clip(tx.Name, 13) };
            if (!tx.Functional) { r.Sub = "--"; r.Note = "DAMAGED"; r.Val = "DMG"; r.Bad = true; }
            else if (tx.Kind == 1)
            {
                bool linked = tx.Laser == MyLaserAntennaStatus.Connected;
                r.Sub = Clip(tx.Link ?? "NO TARGET", 18);
                r.Note = tx.On ? LaserText[Math.Max(0, Math.Min(LaserText.Length - 1, (int)tx.Laser))] : "OFF";
                r.Val = !tx.On ? "OFF" : linked ? "LINKED" : "SEARCH";
                r.Hl = linked;
            }
            else
            {
                r.Sub = Dist(tx.Radius);
                r.Note = !tx.On ? "OFF" : tx.Broadcasting ? "BROADCASTING" : "SILENT";
                r.Val = !tx.On ? "OFF" : "ONLINE";
            }
            d.Comms.Add(r);
        }
    }

    private static void Guns(Data d, WeaponStatus.Data w)
    {
        d.Guns.Clear();
        var list = new List<WeaponStatus.Wpn>(w.Guns);
        // railguns first: they're the ones worth watching
        list.Sort((a, b) => (a.Kind == 1 ? 0 : 1).CompareTo(b.Kind == 1 ? 0 : 1));
        for (int i = 0; i < list.Count && i < 2; i++)
        {
            var g = list[i];
            string st = !g.Functional || g.Damaged ? "DMG" : !g.On ? "OFF" : g.Over ? "HOT" : g.Loading ? "LOAD" : g.Charging ? "CHRG" : g.Ready ? "READY" : "--";
            d.Guns.Add(new Ctrl
            {
                Key = (g.Kind == 1 ? "R" : g.Kind == 0 ? "P" : g.Kind == 2 ? "T" : "W") + (i + 1),
                V1 = GunShort[Math.Max(0, Math.Min(3, g.Kind))],
                V2 = g.Known ? g.Ammo.ToString(C) : !float.IsNaN(g.Charge) ? Pct(g.Charge) : "--",
                St = st, Bad = st == "DMG" || st == "OFF" || st == "HOT",
                Lamps = L(g.Functional, g.On, g.Ready, g.Known && g.Ammo > 0, g.Tracking, !g.Over),
            });
        }
    }

    private static readonly List<MyInventoryItem> items = new List<MyInventoryItem>();

    private static void Cargo(Data d)
    {
        double vol = 0, max = 0, total = 0;
        var mass = new Dictionary<MyItemType, (double Kg, double Amount)>();
        foreach (var b in d.D.Blocks)
        {
            if (!(b is IMyCargoContainer) || b.Closed || !b.IsFunctional) continue;
            var inv = ((VRage.Game.ModAPI.Ingame.IMyEntity)b).GetInventory(0);
            if (inv == null) continue;
            vol += (double)inv.CurrentVolume; max += (double)inv.MaxVolume;
            items.Clear();
            inv.GetItems(items);
            foreach (var it in items)
            {
                double amount = (double)it.Amount, kg;
                try { kg = amount * it.Type.GetItemInfo().Mass; } catch { kg = 0; }
                mass.TryGetValue(it.Type, out var m);
                mass[it.Type] = (m.Kg + kg, m.Amount + amount);
                total += kg;
            }
        }
        d.CargoFill = max > 0 ? (float)(vol / max) : float.NaN;
        d.CargoKg = total;
        d.Cargo.Clear();
        var top = new List<KeyValuePair<MyItemType, (double Kg, double Amount)>>(mass);
        top.Sort((a, b) => b.Value.Kg.CompareTo(a.Value.Kg));
        for (int i = 0; i < top.Count && i < 3; i++)
        {
            var t = top[i].Key; var v = top[i].Value;
            string kind = t.TypeId.EndsWith("Ore") ? "ORE" : t.TypeId.EndsWith("Ingot") ? "INGOT" : t.TypeId.EndsWith("Component") ? "COMPONENT"
                : t.TypeId.EndsWith("AmmoMagazine") ? "AMMO" : "ITEM";
            bool bulk = kind == "ORE" || kind == "INGOT";
            d.Cargo.Add(new Row
            {
                Title = Clip(t.SubtypeId + (kind == "ORE" && t.SubtypeId != "Stone" && t.SubtypeId != "Ice" ? " ORE" : ""), 14),
                Sub = bulk ? Mass(v.Kg) : "x" + v.Amount.ToString("#,0", C),
                Note = kind + " IN HOLD",
                Val = total > 0 ? Pct((float)(v.Kg / total)) : "--",
                Hl = i == 0,
            });
        }
        if (max <= 0) d.Cargo.Add(new Row { Title = "NO CARGO", Sub = "--", Note = "NO CONTAINERS", Val = "--" });
    }

    private static void Picture(Data d, MyCubeGrid grid)
    {
        var cells = new List<Vector3I>();
        d.BoxLabels.Clear();
        foreach (var pl in d.P.Places)
        {
            if (pl.Kind == 0 && d.BoxLabels.Exists(b => b.Lab == "REACTOR") || pl.Kind == 1 || pl.Kind == 2) continue;
            cells.Add(new Vector3I(pl.Cells[0], pl.Cells[1], pl.Cells[2])); cells.Add(new Vector3I(pl.Cells[3], pl.Cells[4], pl.Cells[5]));
            d.BoxLabels.Add(pl.Kind == 0 ? ("REACTOR", pl.Code + "  " + Pct(d.P.ReacLoad), pl.Hot) : ("DRIVES", d.D.DrivesLit + " OF " + d.D.DriveCount + " LIT", d.D.DrivesDamaged > 0));
        }
        d.Pic = ShipPicRead.Get(grid, "hull", PicAspect, cells, out d.PicWhy);
    }
}
