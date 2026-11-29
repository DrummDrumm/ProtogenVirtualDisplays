using System;
using System.Collections.Generic;
using Sandbox.Game.Entities;
using Sandbox.ModAPI.Ingame;
using VRage.Game;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using IMyLandingGear = SpaceEngineers.Game.ModAPI.Ingame.IMyLandingGear;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Reading the green avionics: drives and power from DriveStatus and PowerGrid, the signals and log from the comms
/// console, the targets and magazines from WeaponStatus, the rooms, ice and cargo from Services (all cached there),
/// and the flight numbers from the seat (the one given, else the main cockpit, a seat in use or any seat). Twice a
/// second; a power sample every 5 s for the five-minute trace. Read only.
/// </summary>
internal static partial class Avionics
{
    private static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();
    private static readonly Dictionary<long, (double Dist, double At)> lastDist = new Dictionary<long, (double, double)>();

    public static Data Read(MyCubeGrid grid, MyCubeBlock seat = null)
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
        d.D = DriveStatus.Read(grid);
        d.P = PowerGrid.Read(grid);
        var cm = CommsConsole.Read(grid);
        var sv = Services.Read(grid);
        var ws = WeaponStatus.Read(grid);
        if (now - d.HistAt >= 5) { d.HistAt = now; d.Pwr.Add((float)d.P.Out); if (d.Samples < 60) d.Samples++; }

        // ---- flight, from the seat
        if (seat == null || seat.Closed) seat = Seat(grid);
        var sc = seat as IMyShipController;
        d.Seat = sc != null;
        var m = seat?.WorldMatrix ?? grid.WorldMatrix;
        Vector3D vel = grid.Physics?.LinearVelocity ?? Vector3D.Zero, g = Vector3D.Zero;
        d.Alt = d.Sea = d.VSpeed = double.NaN;
        if (sc != null)
        {
            vel = sc.GetShipVelocities().LinearVelocity;
            g = sc.GetNaturalGravity();
            d.Damp = sc.DampenersOverride;
            d.Mass = sc.CalculateShipMass().PhysicalMass;
            if (sc.TryGetPlanetElevation(MyPlanetElevation.Surface, out double alt)) d.Alt = alt;
            if (sc.TryGetPlanetElevation(MyPlanetElevation.Sealevel, out double sea)) d.Sea = sea;
        }
        else d.Mass = grid.Physics?.Mass ?? 0;
        d.Speed = vel.Length();
        d.Grav = (float)(g.Length() / 9.81);
        d.InGrav = g.LengthSquared() > 0.01;
        // the level: away from the gravity, else the ecliptic (world up)
        var up = d.InGrav ? -Vector3D.Normalize(g) : Vector3D.Up;
        if (d.InGrav) d.VSpeed = Vector3D.Dot(vel, up);
        double fu = Vector3D.Dot(m.Forward, up);
        d.Pitch = (float)MathHelper.ToDegrees(Math.Asin(MathHelper.Clamp(fu, -1, 1)));
        d.Roll = (float)-MathHelper.ToDegrees(Math.Atan2(Vector3D.Dot(m.Right, up), Vector3D.Dot(m.Up, up)));
        var f = m.Forward - up * fu;
        var north = Vector3D.Forward - up * Vector3D.Dot(Vector3D.Forward, up);
        if (north.LengthSquared() < 1e-6) north = Vector3D.Right - up * Vector3D.Dot(Vector3D.Right, up);
        north.Normalize();
        var east = Vector3D.Cross(north, up);
        if (f.LengthSquared() > 1e-8)
        {
            double h = MathHelper.ToDegrees(Math.Atan2(Vector3D.Dot(f, east), Vector3D.Dot(f, north)));
            d.Heading = (float)((h + 360) % 360);
        }

        // ---- connectors, gear, the core, damage, fuel
        d.Docked = d.Parked = false;
        d.Damaged = 0; d.Core = "--";
        double fuel = 0, fuelMax = 0;
        foreach (var b in d.D.Blocks)
        {
            if (b == null || b.Closed) continue;
            if (b is IMyShipConnector con && con.Status == MyShipConnectorStatus.Connected) d.Docked = true;
            if (b is IMyLandingGear lg && lg.IsLocked) d.Parked = true;
            if (b is IMyReactor && b.HasInventory && b.GetInventory(0) is Sandbox.Game.MyInventory ri) { fuel += (double)ri.CurrentVolume; fuelMax += (double)ri.MaxVolume; }
            var sl = b.SlimBlock;
            if (sl != null && sl.MaxIntegrity > 0 && sl.Integrity < sl.MaxIntegrity * 0.999f) d.Damaged++;
            string sub = b.BlockDefinition?.Id.SubtypeName ?? "";
            if (d.Core == "--" && sub.IndexOf("shipcore", StringComparison.OrdinalIgnoreCase) >= 0)
                d.Core = (b.BlockDefinition.DisplayNameText ?? sub).ToUpperInvariant();
        }
        d.Fuel = fuelMax > 0 ? (float)(fuel / fuelMax) : float.NaN;
        d.Class = (grid.GridSizeEnum == MyCubeSize.Large ? "LARGE " : "SMALL ") + (grid.IsStatic ? "STATION" : "SHIP");
        d.Blocks = 0;
        foreach (var gg in MyCubeGridGroups.Static.Mechanical.GetGroup(grid)?.Nodes ?? new HashSet<VRage.Groups.MyGroups<MyCubeGrid, MyGridMechanicalGroupData>.Node>())
            d.Blocks += gg.NodeData.BlocksCount;
        if (d.Blocks == 0) d.Blocks = grid.BlocksCount;

        // ---- services and weapons
        d.Air = sv.Air; d.O2 = sv.O2; d.Water = sv.Water; d.Gas2 = sv.Gas2Short; d.Ice = sv.Ice; d.Cargo = sv.Cargo; d.Leaks = sv.Leaks;
        long ammo = 0, mag = 0;
        foreach (var w in ws.Guns) if (w.Known && w.Mag > 0) { ammo += w.Ammo; mag += w.Mag; }
        d.Ammo = mag > 0 ? (float)ammo / mag : float.NaN;
        d.Track = ws.Target ?? ""; d.TrackDist = ws.TargetDist;

        // ---- antennas and contacts
        d.Ant = d.Bcn = 0; d.Antennas = d.AntennasOn = 0; d.AntOn.Clear();
        string laser = "--";
        foreach (var tx in cm.Txs)
        {
            bool on = tx.On && tx.Functional;
            if (tx.Kind == 0)
            {
                d.Antennas++; if (on) d.AntennasOn++;
                d.AntOn.Add(on && tx.Broadcasting);
                if (on && tx.Broadcasting) d.Ant = Math.Max(d.Ant, tx.Radius);
            }
            else if (tx.Kind == 2) { if (on) d.Bcn = Math.Max(d.Bcn, tx.Radius); }
            else
            {
                string st = tx.Laser == MyLaserAntennaStatus.Connected ? "LINKED" : tx.Laser == MyLaserAntennaStatus.Idle ? "IDLE" : "SEEKING";
                if (laser != "LINKED") laser = st;
            }
        }
        d.Laser = laser;
        d.Range = Math.Max(1000, d.Ant > 0 ? d.Ant : cm.Range > 0 ? cm.Range : 50000);
        d.Contacts.Clear(); d.Hostile = 0;
        foreach (var s in cm.Sigs)
        {
            var rel = s.Pos - m.Translation;
            float x = (float)(Vector3D.Dot(rel, m.Right) / d.Range), y = (float)(Vector3D.Dot(rel, m.Forward) / d.Range), u = (float)(Vector3D.Dot(rel, m.Up) / d.Range);
            double closing = 0;
            if (lastDist.TryGetValue(s.Id, out var ld) && now - ld.At > 0.2) closing = (ld.Dist - s.Dist) / (now - ld.At);
            lastDist[s.Id] = (s.Dist, now);
            d.Contacts.Add(new Contact
            {
                Name = s.Name, Kind = s.Kind, Dist = s.Dist, Rel = s.Rel, X = x, Y = y, U = u, Closing = closing,
                Brg = (float)MathHelper.ToDegrees(Math.Atan2(x, y)),
            });
            if (s.Rel == 2) d.Hostile++;
        }
        if (lastDist.Count > 500) lastDist.Clear();
        d.Contacts.Sort((a, b) => a.Dist.CompareTo(b.Dist));

        // ---- the alerts and the log
        d.Alerts.Clear();
        void Al(string text, int level, bool box = false) => d.Alerts.Add(new Alert { Text = text, Level = level, Box = box });
        if (d.Hostile > 0) Al("HOSTILE  " + d.Hostile + " IN RANGE", 2, true);
        if (d.Leaks > 0) Al("AIR LEAK  " + d.Leaks + (d.Leaks == 1 ? " ROOM" : " ROOMS"), 2, true);
        if (!float.IsNaN(d.O2) && d.O2 < 0.2f) Al("O2 LOW  " + Pct(d.O2), 1, true);
        // the drives' propellant (H2O, H2; electric drives: the batteries)
        if (!float.IsNaN(d.D.Water) && d.D.Water < 0.1f) Al(d.D.Prop + " LOW  " + Pct(d.D.Water), 2);
        else if (d.D.DriveCount > 0 && d.D.HasWater) Al((d.D.Electric ? "POWER" : d.D.Prop) + " FEED OK", 0);
        if (d.D.DrivesDamaged > 0) Al("DRIVES DAMAGED  " + d.D.DrivesDamaged, 2);
        if (d.D.DrivesOffAxis > 0) Al("DRIVES OFF AXIS  " + d.D.DrivesOffAxis, 2);
        if (d.D.DriveCount > d.D.DrivesOn) Al("DRIVES OFF  " + (d.D.DriveCount - d.D.DrivesOn), 1);
        if (d.Damaged > 0) Al("HULL DAMAGE  " + d.Damaged + " BLK", 2);
        if (d.Docked) Al("CONNECTOR LOCKED", 0, true);
        if (d.P.Load > 0.85f) Al("BUS LOAD HIGH  " + Pct(d.P.Load), 1);
        if (d.Ant > 0) Al("ANTENNA  " + Dist(d.Ant), 0);
        d.Log.Clear();
        foreach (var l in cm.Log) d.Log.Add((l.Text, l.Col));
        return d;
    }

    private static MyCubeBlock Seat(MyCubeGrid grid)
    {
        MyCubeBlock any = null, used = null;
        foreach (var b in grid.GetFatBlocks())
        {
            if (!(b is IMyShipController sc) || b.Closed) continue;
            if (sc.IsMainCockpit) return b;
            if (used == null && sc.IsUnderControl) used = b;
            if (any == null && sc.CanControlShip) any = b;
        }
        return used ?? any;
    }
}
