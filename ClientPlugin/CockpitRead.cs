using System;
using System.Collections.Generic;
using Sandbox.Game.Entities;
using Sandbox.ModAPI.Ingame;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using IMyAirVent = SpaceEngineers.Game.ModAPI.Ingame.IMyAirVent;
using IMyLandingGear = SpaceEngineers.Game.ModAPI.Ingame.IMyLandingGear;
using IMySolarPanel = SpaceEngineers.Game.ModAPI.Ingame.IMySolarPanel;
using IMyCargoContainer = Sandbox.ModAPI.Ingame.IMyCargoContainer;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Reading the cockpit console set: the ship console's reading (thrust, tanks, batteries, load), the drive reader
/// (drives, oxygen, reactor, integrity), the guns and their target, and a lamp for each function aboard. Read only,
/// about three times a second.
/// </summary>
internal static partial class Cockpit
{
    private static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();

    public static Data Read(MyCubeGrid grid, MyCubeBlock screen)
    {
        if (!ships.TryGetValue(grid.EntityId, out var d))
        {
            if (ships.Count > 16) ships.Clear();
            ships[grid.EntityId] = d = new Data();
        }
        double now = Now;
        if (now - d.ReadAt < 0.3) return d;
        d.ReadAt = now;
        try { Sum(d, grid, screen, now); }
        catch (Exception e) { Plugin.Log.Throttled("cockpit: reading the ship failed: " + e.Message); }
        return d;
    }

    private static void Sum(Data d, MyCubeGrid grid, MyCubeBlock screen, double now)
    {
        var sd = ShipConsole.Read(grid, screen);
        var fwd = screen is IMyShipController ? screen : ShipConsole.Forward(sd, screen);
        var ds = DriveStatus.Read(grid);
        var ws = WeaponStatus.Read(grid);
        d.Ship = grid.DisplayName ?? "";

        Array.Clear(d.Fns, 0, d.Fns.Length);
        d.Damaged = 0;
        foreach (var b in sd.Blocks)
        {
            if (b == null || b.Closed) continue;
            bool damaged = !b.IsFunctional || (b.SlimBlock != null && b.SlimBlock.Integrity < b.SlimBlock.MaxIntegrity - 0.01f);
            if (b.SlimBlock != null && !b.IsFunctional) d.Damaged++;
            bool on = b.IsFunctional && (!(b is IMyFunctionalBlock fb) || fb.Enabled);
            Fn f;
            switch (b)
            {
                case IMyThrust _: f = DriveStatus.IsDrive(b) ? Fn.Drives : Fn.Rcs; break;
                case IMyGyro _: f = Fn.Gyros; break;
                case IMyReactor _: f = Fn.Reactors; break;
                case IMyBatteryBlock _: f = Fn.Batteries; break;
                case IMySolarPanel _: f = Fn.Solar; break;
                case IMyGasGenerator _: f = Fn.O2Gen; break;
                case IMyAirVent _: f = Fn.Vents; break;
                case IMyGasTank _: f = Fn.Tanks; break;
                case IMyRadioAntenna antenna: f = Fn.Antennas; on = on && antenna.EnableBroadcasting; break;
                case IMyBeacon _: f = Fn.Beacons; break;
                case IMyLaserAntenna _: f = Fn.Laser; break;
                case IMyShipConnector _: f = Fn.Connectors; break;
                case IMyLandingGear _: f = Fn.Gear; break;
                case IMyLightingBlock _: f = Fn.Lights; break;
                case IMyDoor _: f = ShipApps.IsAirlock(b) ? Fn.Airlocks : Fn.Doors; on = b.IsFunctional; break;
                case IMySensorBlock _: case IMyOreDetector _: f = Fn.Sensors; break;
                case IMyCargoContainer _: f = Fn.Cargo; on = b.IsFunctional; break;
                default: continue;
            }
            Add(d, f, on, damaged);
        }
        foreach (var w in ws.Guns)
        {
            if (w.B == null || w.B.Closed) continue;
            Add(d, Fn.Weapons, w.On && w.Functional, w.Damaged || !w.Functional);
        }
        d.WeaponsReady = ws.Ready;

        var sc = fwd as IMyShipController;
        d.Dampeners = sd.Dampeners;
        d.Fns[(int)Fn.Damp] = new Lamp { Count = sc != null ? 1 : 0, On = sd.Dampeners ? 1 : 0 };
        d.Docked = sd.Docked; d.DockReady = sd.DockReady; d.Gear = sd.Gear;

        d.LoadMW = sd.Load; d.LoadMaxMW = sd.LoadMax;
        d.Load = sd.LoadMax > 0 ? F(sd.Load / sd.LoadMax) : float.NaN;
        d.Bat = sd.BatMax > 0 ? F(sd.BatStored / sd.BatMax) : float.NaN;
        d.BatFlow = sd.BatIn - sd.BatOut;
        d.Water = sd.Water; d.Cargo = sd.Cargo; d.Prop = sd.PropName;
        d.O2 = ds.O2; d.Reactor = ds.Reac; d.Hull = ds.Integ;
        d.Thr = F(ds.Thr);
        Array.Copy(sd.Thrust, d.Thrust, 6);
        Array.Copy(sd.ThrustMax, d.ThrustMax, 6);

        var m = fwd?.WorldMatrix ?? grid.WorldMatrix;
        var phys = grid.Physics;
        var v = (Vector3D)(phys?.LinearVelocity ?? Vector3.Zero);
        var a = (Vector3D)(phys?.LinearAcceleration ?? Vector3.Zero);
        var w3 = (Vector3D)(phys?.AngularVelocity ?? Vector3.Zero);
        d.Speed = (float)v.Length(); d.Accel = (float)a.Length();
        d.Ahead = (float)Vector3D.Dot(v, m.Forward); d.Right = (float)Vector3D.Dot(v, m.Right); d.Up = (float)Vector3D.Dot(v, m.Up);
        d.PitchRate = (float)Vector3D.Dot(w3, m.Right); d.YawRate = (float)-Vector3D.Dot(w3, m.Up); d.RollRate = (float)Vector3D.Dot(w3, m.Forward);
        // level to the gravity, or to the ecliptic out in space
        Vector3D g = sc != null ? sc.GetNaturalGravity() : Vector3D.Zero;
        var up = g.LengthSquared() > 0.01 ? -Vector3D.Normalize(g) : Vector3D.Up;
        double r = Vector3D.Dot(m.Right, up), u = Vector3D.Dot(m.Up, up);
        d.Roll = r * r + u * u > 0.001 ? (float)-Math.Atan2(r, u) : 0;

        d.Target = ws.Target; d.TargetDist = ws.TargetDist; d.HasBearing = false;
        if (ws.HasPos && ws.Target != null)
        {
            var dir = ws.TargetPos - m.Translation;
            if (dir.LengthSquared() > 1e-6)
            {
                dir.Normalize();
                double front = Vector3D.Dot(dir, m.Forward), right = Vector3D.Dot(dir, m.Right), above = Vector3D.Dot(dir, m.Up);
                double off = Math.Acos(MathHelper.Clamp(front, -1, 1)) / (Math.PI / 2), side = Math.Sqrt(right * right + above * above);
                d.Bx = side > 1e-6 ? (float)(right / side * off) : 0;
                d.By = side > 1e-6 ? (float)(-above / side * off) : 0;
                d.HasBearing = true;
            }
        }

        if (now - d.SampleAt >= 1)
        {
            d.SampleAt = now;
            if (d.HN == Data.Samples)
            {
                Array.Copy(d.HLoad, 1, d.HLoad, 0, Data.Samples - 1);
                Array.Copy(d.HFlow, 1, d.HFlow, 0, Data.Samples - 1);
                Array.Copy(d.HThr, 1, d.HThr, 0, Data.Samples - 1);
                d.HN--;
            }
            d.HLoad[d.HN] = float.IsNaN(d.Load) ? 0 : d.Load;
            d.HFlow[d.HN] = d.BatFlow;
            d.HThr[d.HN] = d.Thr;
            d.HN++;
        }
    }

    /// <summary>A key pressed with the mouse: what the game's own key does from this seat (Z, L, P, O).</summary>
    public static void Press(MyCockpit seat, int fn)
    {
        if (seat?.CubeGrid == null) return;
        switch ((Fn)fn)
        {
            case Fn.Damp: seat.SwitchDamping(); break;
            case Fn.Lights: seat.SwitchLights(); break;
            case Fn.Gear: case Fn.Connectors: seat.SwitchParkedStatus(); break;
            case Fn.Antennas: seat.SwitchBroadcasting(); break;
            default: return;
        }
        if (ships.TryGetValue(seat.CubeGrid.EntityId, out var d)) d.ReadAt = -100; // show the new state at once
    }

    private static void Add(Data d, Fn f, bool on, bool damaged)
    {
        var l = d.Fns[(int)f];
        l.Count++;
        if (on) l.On++;
        if (damaged) l.Bad++;
        d.Fns[(int)f] = l;
    }
}
