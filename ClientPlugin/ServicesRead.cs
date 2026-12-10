using System;
using System.Collections.Generic;
using System.Reflection;
using Sandbox.Definitions;
using Sandbox.Game.Entities;
using Sandbox.ModAPI.Ingame;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using IMyAirVent = SpaceEngineers.Game.ModAPI.Ingame.IMyAirVent;
using IMyGravityGeneratorBase = SpaceEngineers.Game.ModAPI.Ingame.IMyGravityGeneratorBase;
using IMyMedicalRoom = SpaceEngineers.Game.ModAPI.Ingame.IMyMedicalRoom;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Reading the ship-services panel from DriveStatus's block list (the ship and anything joined by rotors and pistons):
/// vents, doors, oxygen and water tanks, batteries, generators and their ice, gravity, medical rooms and survival kits,
/// lights, connectors and cargo. The panel sums each type up and names a block only when it needs attention. Twice a second; the trends compare with the reading 3 s before, the tanks' graphs take
/// a sample every 5 s. Read only.
/// </summary>
internal static partial class Services
{
    internal sealed class Prev { public double At = -100; public readonly float[] V = new float[6]; }
    internal static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();
    internal static readonly Dictionary<long, Prev> prevs = new Dictionary<long, Prev>();
    internal static readonly Dictionary<long, List<float>> hist = new Dictionary<long, List<float>>();
    internal static readonly Dictionary<(long, int), List<float>> totals = new Dictionary<(long, int), List<float>>();

    public static Data Read(MyCubeGrid grid)
    {
        if (!ships.TryGetValue(grid.EntityId, out var d))
        {
            if (ships.Count > 16) { ships.Clear(); prevs.Clear(); hist.Clear(); totals.Clear(); }
            ships[grid.EntityId] = d = new Data();
            prevs[grid.EntityId] = new Prev();
        }
        double now = Now;
        if (now - d.ReadAt < 0.5) return d;
        d.ReadAt = now;
        d.Ship = grid.DisplayName ?? "";
        var blocks = DriveStatus.Read(grid).Blocks;
        bool sample = now - d.HistAt >= 5;
        if (sample) d.HistAt = now;

        d.Vents.Clear(); d.Doors.Clear(); d.DoorList.Clear(); d.AirlockList.Clear(); d.Tanks.Clear(); d.Rooms.Clear(); d.List.Clear(); d.Needs.Clear();
        d.Gens = d.GensOn = d.VentCount = d.VentsSealed = d.Grav = d.GravOn = d.Med = d.MedOn = d.DoorCount = d.DoorsClosed = d.AirlockCount = d.AirlocksClosed = d.Docks = d.DocksLocked = d.Lights = d.LightsOn = d.Leaks = 0;
        double hy = 0, hyCap = 0;
        int hn = 0;
        double o2 = 0, o2Cap = 0, w = 0, wCap = 0, bat = 0, batMax = 0, batIn = 0, batOut = 0, ice = 0, iceMax = 0, cargo = 0, cargoMax = 0, air = 0;
        int o2n = 0, wn = 0, batteries = 0, lowBatteries = 0;
        var hydrogen = new List<(string Name, string Problem, float V, int State)>();
        foreach (var b in blocks)
        {
            if (b == null || b.Closed) continue;
            switch (b)
            {
                case IMyAirVent v:
                {
                    d.VentCount++;
                    VentRoom.Read(v, out bool sealedRoom, out float a);
                    bool on = v.Enabled && v.IsFunctional;
                    if (on && sealedRoom) d.VentsSealed++;
                    int st = !on ? 0 : !sealedRoom ? 3 : a < 0.5f && !v.Depressurize ? 2 : 1;
                    if (st == 3) d.Leaks++;
                    d.Vents.Add(st);
                    d.Rooms.Add((v.CustomName ?? "VENT", a, st));
                    air += a;
                    break;
                }
                case IMyDoor door:
                {
                    var ds = door.Status;
                    int dst = !door.IsFunctional ? 0 : ds == DoorStatus.Closed ? 1 : ds == DoorStatus.Open ? 3 : 2;
                    if (ShipApps.IsAirlock(b))
                    {
                        // airlocks are counted apart from doors
                        d.AirlockCount++;
                        if (ds == DoorStatus.Closed) d.AirlocksClosed++;
                        d.AirlockList.Add((door.CustomName ?? "AIRLOCK", dst));
                        break;
                    }
                    d.DoorCount++;
                    if (ds == DoorStatus.Closed) d.DoorsClosed++;
                    d.Doors.Add(dst);
                    d.DoorList.Add((door.CustomName ?? "DOOR", dst));
                    break;
                }
                case IMyGasTank tank:
                {
                    string gas = ShipApps.GasOf(b);
                    if (gas != "Water" && gas != "Oxygen" && gas != "Hydrogen") break;
                    double cap = tank.Capacity, fill = tank.FilledRatio;
                    if (gas == "Water") { w += cap * fill; wCap += cap; wn++; }
                    else if (gas == "Hydrogen") { hy += cap * fill; hyCap += cap; hn++; }
                    else { o2 += cap * fill; o2Cap += cap; o2n++; }
                    if (!hist.TryGetValue(b.EntityId, out var h)) hist[b.EntityId] = h = new List<float>();
                    if (sample || h.Count == 0) { h.Add((float)fill); if (h.Count > 10) h.RemoveAt(0); }
                    int trend = h.Count >= 2 ? Math.Sign(Math.Round((h[h.Count - 1] - h[0]) * 200)) : 0;
                    bool bad = !b.IsFunctional || !tank.Enabled;
                    var tk = new Tank
                    {
                        Code = gas == "Water" ? "W-" + wn : gas == "Hydrogen" ? "H-" + hn : "O-" + o2n, Name = tank.CustomName ?? "", Fill = (float)fill,
                        State = bad ? 3 : trend, Status = !b.IsFunctional ? "DAMAGED" : !tank.Enabled ? "OFF" : tank.Stockpile ? "STOCKPILE" : trend > 0 ? "FILLING" : trend < 0 ? "DRAINING" : "STABLE",
                        Cap = cap >= 1e6 ? (cap / 1e6).ToString("0.0", C) + " ML" : (cap / 1000).ToString("0", C) + " KL",
                    };
                    tk.Hist.AddRange(h);
                    // a card of its own only when there's something wrong with it
                    if (bad || tank.Stockpile || fill < 0.2) d.Tanks.Add(tk);
                    break;
                }
                case IMyBatteryBlock bb:
                    batteries++;
                    if (!b.IsFunctional || !bb.Enabled || (bb.MaxStoredPower > 0 && bb.CurrentStoredPower / bb.MaxStoredPower < 0.15f)) lowBatteries++;
                    bat += bb.CurrentStoredPower; batMax += bb.MaxStoredPower; batIn += bb.CurrentInput; batOut += bb.CurrentOutput;
                    break;
                case IMyGasGenerator gen:
                    d.Gens++;
                    if (gen.Enabled && gen.IsWorking) d.GensOn++;
                    if (b.HasInventory && b.GetInventory(0) is Sandbox.Game.MyInventory gi) { ice += (double)gi.CurrentVolume; iceMax += (double)gi.MaxVolume; }
                    break;
                case IMyGravityGeneratorBase g:
                    d.Grav++;
                    if (g.Enabled && g.IsWorking) d.GravOn++;
                    break;
                case IMyMedicalRoom m:
                    d.Med++;
                    if (m.Enabled && m.IsWorking) d.MedOn++;
                    break;
                case IMyLightingBlock l:
                    d.Lights++;
                    if (l.Enabled && l.IsWorking) d.LightsOn++;
                    break;
                case IMyShipConnector con:
                    d.Docks++;
                    if (con.Status == MyShipConnectorStatus.Connected) d.DocksLocked++;
                    break;
                case IMyCargoContainer _:
                    if (b.HasInventory && b.GetInventory(0) is Sandbox.Game.MyInventory ci) { cargo += (double)ci.CurrentVolume; cargoMax += (double)ci.MaxVolume; }
                    break;
            }
            Check(b, d.Needs, hydrogen);
            // survival kits count as medical
            if (b is IMyFunctionalBlock fb && !(b is IMyMedicalRoom) && (b.BlockDefinition?.Id.TypeId.ToString() ?? "").EndsWith("SurvivalKit", StringComparison.Ordinal))
            {
                d.Med++;
                if (fb.Enabled && fb.IsWorking) d.MedOn++;
            }
        }
        float F(double a, double m) => m > 0 ? (float)(a / m) : float.NaN;
        // the second gas: water (SDX2), else hydrogen on a ship with hydrogen tanks and no water (vanilla)
        bool useH = wn == 0 && hn > 0;
        d.Gas2 = useH ? "HYDROGEN" : "WATER"; d.Gas2Short = useH ? "H2" : "H2O";
        d.O2 = F(o2, o2Cap); d.Water = useH ? F(hy, hyCap) : F(w, wCap); d.Pwr = F(bat, batMax); d.Ice = F(ice, iceMax); d.Cargo = F(cargo, cargoMax);
        d.Air = d.VentCount > 0 ? (float)(air / d.VentCount) : float.NaN;
        // hydrogen tanks only count when they are the second gas
        if (useH) d.Needs.AddRange(hydrogen);
        else d.Tanks.RemoveAll(k => k.Code[0] == 'H');
        d.Needs.Sort((a, b) => a.State != b.State ? b.State.CompareTo(a.State) : string.CompareOrdinal(a.Name, b.Name));
        d.Rooms.RemoveAll(r => r.State == 1);
        d.DoorList.RemoveAll(r => r.State == 1);
        d.AirlockList.RemoveAll(r => r.State == 1);
        d.TankCount = o2n + (useH ? hn : wn);
        d.Tanks.Sort((a, b) => a.Code[0] != b.Code[0] ? b.Code[0].CompareTo(a.Code[0]) : string.CompareOrdinal(a.Name, b.Name));
        d.DoorList.Sort((a, b) => a.State != b.State ? b.State.CompareTo(a.State) : string.CompareOrdinal(a.Name, b.Name));
        d.AirlockList.Sort((a, b) => a.State != b.State ? b.State.CompareTo(a.State) : string.CompareOrdinal(a.Name, b.Name));
        d.Rooms.Sort((a, b) => a.State != b.State ? b.State.CompareTo(a.State) : string.CompareOrdinal(a.Name, b.Name));

        // the trends: against the reading 3 s ago (the battery by its flow)
        var pv = prevs[grid.EntityId];
        var cur = new[] { d.O2, d.Water, d.Pwr, d.Air, d.Ice, d.Cargo };
        if (now - pv.At >= 3)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = pv.V[i], c = cur[i];
                d.Trend[i] = pv.At < 0 || float.IsNaN(a) || float.IsNaN(c) ? 0 : c - a > 0.002f ? 1 : a - c > 0.002f ? -1 : 0;
                pv.V[i] = c;
            }
            pv.At = now;
        }
        d.Trend[2] = batIn - batOut > 0.01 ? 1 : batOut - batIn > 0.01 ? -1 : 0;

        // a card per type, ahead of the ones that need attention
        var cards = new List<Tank>();
        void Card(int type, string code, int count, string one, string many, float fill, int trend, string cap, int alerts)
        {
            if (count == 0) return;
            var key = (grid.EntityId, type);
            if (!totals.TryGetValue(key, out var h)) totals[key] = h = new List<float>();
            if ((sample || h.Count == 0) && !float.IsNaN(fill)) { h.Add(fill); if (h.Count > 10) h.RemoveAt(0); }
            var k = new Tank
            {
                Code = code, Name = count + " " + (count == 1 ? one : many), Fill = float.IsNaN(fill) ? 0 : fill, Cap = cap,
                State = alerts > 0 ? 3 : trend, Status = alerts > 0 ? alerts + (alerts == 1 ? " ALERT" : " ALERTS") : trend > 0 ? "FILLING" : trend < 0 ? "DRAINING" : "STABLE",
            };
            k.Hist.AddRange(h);
            cards.Add(k);
        }
        string Litres(double cap) => cap >= 1e6 ? (cap / 1e6).ToString("0.0", C) + " ML" : (cap / 1000).ToString("0", C) + " KL";
        Card(0, "O2", o2n, "TANK", "TANKS", d.O2, d.Trend[0], Litres(o2Cap), d.Tanks.FindAll(k => k.Code[0] == 'O').Count);
        Card(1, d.Gas2Short, useH ? hn : wn, "TANK", "TANKS", d.Water, d.Trend[1], Litres(useH ? hyCap : wCap), d.Tanks.FindAll(k => k.Code[0] != 'O').Count);
        Card(2, "ICE", d.Gens, "GENERATOR", "GENERATORS", d.Ice, d.Trend[4], d.Gens + " GEN", d.Needs.FindAll(n => n.Problem == "NO ICE").Count);
        Card(3, "BAT", batteries, "BATTERY", "BATTERIES", d.Pwr, d.Trend[2], batMax.ToString("0.0", C) + " MWH", lowBatteries);
        d.Tanks.InsertRange(0, cards);

        // the services list
        void Row(string l, float v, string val, int st) => d.List.Add(new Svc { Label = l, V = v, Val = val, State = st });
        Row("LIFE SUPPORT", d.Air, d.VentCount == 0 ? "--" : Pct(d.Air), d.Leaks > 0 ? 3 : d.Air < 0.5f ? 2 : 1);
        Row("OXYGEN STORE", d.O2, Pct(d.O2), d.O2 < 0.2f ? 2 : 1);
        Row(useH ? "HYDROGEN STORE" : "WATER RECLAMATION", d.Water, Pct(d.Water), d.Water < 0.1f ? 3 : d.Water < 0.25f ? 2 : 1);
        Row("ICE SUPPLY", d.Ice, Pct(d.Ice), d.Gens > 0 && d.Ice < 0.05f ? 2 : 1);
        Row("POWER STORE", d.Pwr, Pct(d.Pwr), d.Pwr < 0.15f ? 2 : 1);
        Row("GRAVITY", d.Grav > 0 ? (float)d.GravOn / d.Grav : float.NaN, d.Grav == 0 ? "--" : d.GravOn + "/" + d.Grav, 1);
        Row("MEDICAL", d.Med > 0 ? (float)d.MedOn / d.Med : float.NaN, d.Med == 0 ? "--" : d.MedOn + "/" + d.Med, d.Med > 0 && d.MedOn == 0 ? 2 : 1);
        Row("LIGHTING", d.Lights > 0 ? (float)d.LightsOn / d.Lights : float.NaN, d.Lights == 0 ? "--" : Pct((float)d.LightsOn / d.Lights), 1);
        return d;
    }

    /// <summary>
    /// What's wrong with a block, if anything: broken or damaged for every type; switched off or unpowered for the
    /// ones that should always run (doors, lights, connectors and cargo are switched off on purpose).
    /// </summary>
    private static void Check(MyCubeBlock b, List<(string Name, string Problem, float V, int State)> needs, List<(string Name, string Problem, float V, int State)> hydrogen)
    {
        var fb = b as IMyFunctionalBlock;
        bool medical = b is IMyMedicalRoom || (fb != null && (b.BlockDefinition?.Id.TypeId.ToString() ?? "").EndsWith("SurvivalKit", StringComparison.Ordinal));
        string gas = b is IMyGasTank ? ShipApps.GasOf(b) : null;
        bool tankCounts = gas == "Water" || gas == "Oxygen" || gas == "Hydrogen";
        bool powered = medical || tankCounts || b is IMyAirVent || b is IMyBatteryBlock || b is IMyGasGenerator || b is IMyGravityGeneratorBase;
        if (!powered && !(b is IMyDoor || b is IMyLightingBlock || b is IMyShipConnector || b is IMyCargoContainer)) return;
        bool off = powered && fb != null && !fb.Enabled;
        string problem = null;
        float v = float.NaN;
        int state = 2;
        switch (b)
        {
            case IMyAirVent vent:
                VentRoom.Read(vent, out bool airtight, out v);
                if (!airtight) { problem = "LEAK"; state = 3; }
                else if (!vent.Depressurize && v < 0.5f) problem = "THIN AIR";
                break;
            case IMyDoor door:
                if (door.Status == DoorStatus.Open) { problem = "OPEN"; state = 3; }
                break;
            case IMyGasTank tank:
                if (!tankCounts) return;
                v = (float)tank.FilledRatio;
                if (tank.Stockpile) problem = "STOCKPILE";
                else if (v < 0.2f) { problem = "LOW"; if (v < 0.05f) state = 3; }
                break;
            case IMyBatteryBlock bb:
                v = bb.MaxStoredPower > 0 ? bb.CurrentStoredPower / bb.MaxStoredPower : 0;
                if (v < 0.15f) problem = "LOW";
                break;
            case IMyGasGenerator _:
                if (b.HasInventory && b.GetInventory(0) is Sandbox.Game.MyInventory inv && (double)inv.CurrentVolume <= 0) problem = "NO ICE";
                break;
        }
        if (!b.IsFunctional) { problem = "BROKEN"; state = 3; }
        else if (off) { problem = "OFF"; state = 2; }
        else if (problem == null && powered && fb != null && !fb.IsWorking) problem = "NO POWER";
        else if (problem == null && b.SlimBlock != null && b.SlimBlock.Integrity < b.SlimBlock.MaxIntegrity - 0.01f) problem = "DAMAGED";
        if (problem == null) return;
        (gas == "Hydrogen" ? hydrogen : needs).Add(((b as IMyTerminalBlock)?.CustomName ?? "BLOCK", problem, v, state));
    }
}

/// <summary>
/// A vent's room: sealed or not, and its air. The game works rooms out only where the world runs (single player, or the
/// server), and a vent's own CanPressurize and GetOxygenLevel read that: on a server's client they'd call every vent
/// leaking. There the server's last word on the vent's room is used, as the vent's own terminal info does.
/// </summary>
internal static class VentRoom
{
    private static FieldInfo fInfo;
    private static PropertyInfo pValue;
    private static bool failed;

    public static void Read(IMyAirVent vent, out bool airtight, out float air)
    {
        if (!Sandbox.Game.Multiplayer.Sync.IsServer && vent is SpaceEngineers.Game.Entities.Blocks.MyAirVent v && Synced(v, out var info))
        {
            airtight = info.IsRoomAirtight;
            air = !v.IsWorking ? 0 : airtight ? info.OxygenLevel : info.RoomEnvironmentOxygen;
            return;
        }
        airtight = vent.CanPressurize;
        air = vent.GetOxygenLevel();
    }

    private static bool Synced(SpaceEngineers.Game.Entities.Blocks.MyAirVent v, out SpaceEngineers.Game.Entities.Blocks.MyAirVentBlockRoomInfo info)
    {
        info = default;
        if (failed) return false;
        try
        {
            if (fInfo == null)
            {
                fInfo = typeof(SpaceEngineers.Game.Entities.Blocks.MyAirVent).GetField("m_blockRoomInfo", BindingFlags.Instance | BindingFlags.NonPublic);
                pValue = fInfo?.FieldType.GetProperty("Value");
                if (pValue == null) { failed = true; return false; }
            }
            if (!(pValue.GetValue(fInfo.GetValue(v)) is SpaceEngineers.Game.Entities.Blocks.MyAirVentBlockRoomInfo r)) return false;
            info = r;
            return true;
        }
        catch { failed = true; return false; }
    }
}
