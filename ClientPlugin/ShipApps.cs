using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Sandbox.Definitions;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Cube;
using Sandbox.Game.World;
using Sandbox.ModAPI.Ingame;
using VRage;
using VRage.Game;
using VRage.Game.Entity;
using VRage.ObjectBuilders;
using VRageMath;
using IMyCargoContainer = Sandbox.ModAPI.Ingame.IMyCargoContainer;
using IMySolarPanel = SpaceEngineers.Game.ModAPI.Ingame.IMySolarPanel;
using IMyAirVent = SpaceEngineers.Game.ModAPI.Ingame.IMyAirVent;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The built-in ship apps: status, power, fuel (water and hydrogen), life support, cargo and flight, read from the ship
/// you sit in (and anything on it by rotors and pistons, not ships docked by connector). The ship is read on this PC
/// from what your game already has: about once a second for the numbers, every 5 s for the block lists.
/// </summary>
internal static class ShipApps
{
    public const string Status = "ship.status", Power = "ship.power", Reactor = "ship.reactor", ReactorHolo = "ship.reactorholo", Console = "ship.console", ConsolePower = "ship.consolepower", Tunnel = "ship.approach", Drives = "ship.drives", Weapons = "ship.weapons", Railgun = "ship.railgun", Comms = "ship.comms", Reaction = "ship.reaction", Hull = "ship.hull", PowerGrid = "ship.powergrid", Master = "ship.master", Master2 = "ship.master2", Fire = "ship.fire", Scope = "ship.scope", Feed = "ship.feed", FeedView = "ship.feedview", Svc = "ship.services", SvcAir = "ship.services.air", SvcList = "ship.services.list", SvcTanks = "ship.services.tanks", AviFlight = "ship.avi.flight", AviDrives = "ship.avi.drives", AviSensors = "ship.avi.sensors", AviSystems = "ship.avi.systems", AviStrip = "ship.avi.strip", Fuel = "ship.fuel", Life = "ship.o2", Cargo = "ship.cargo", Flight = "ship.flight", CkOhl = "ship.ck.overheadl", CkOhr = "ship.ck.overheadr", CkThrust = "ship.ck.thrust", CkTelemetry = "ship.ck.telemetry", CkDock = "ship.ck.docking", CkReticle = "ship.ck.reticle", CkBoard = "ship.ck.board", CkScanner = "ship.ck.scanner", CkAll = "ship.ck.all", CkColumns = "ship.ck.columns";

    private static readonly (string Key, string Label, string Tip)[] Consoles =
    {
        // SHIP
        (Status, "SHIP - Status (simple)", "The ship at a glance: speed, mass, power, the drives' propellant, oxygen, jump drive charge when fitted, cargo, damage, dampeners and docking"),
        (Cargo, "SHIP - Cargo (simple)", "How full the cargo is and the most of what's aboard, by weight"),
        (Console, "SHIP - Ship console", "The ship console: tanks, systems on and damaged, RCS thrust and turning each way, the burn plan to stop, and the battery cells"),
        (ConsolePower, "SHIP - Ship console (power history)", "The ship console with the last two minutes of power load and what the ship can make in place of the burn plan"),
        (Hull, "SHIP - Hull console (orange)", "The orange hull console: Damage Control's picture of the ship recoloured, with its damage, reactor and drives marked; drives, power, antennas and drive controls on the left; power and thrust history, water, the cargo hold and the guns on the right"),
        // POWER
        (Power, "POWER - Power (simple)", "Batteries (charge, in, out, time left), reactors, solar and the load against what the ship can make"),
        (Reactor, "POWER - Reactor", "The reactor console: output, load and battery gauges, and the containment ring with fuel, battery and a lamp for each reactor"),
        (ReactorHolo, "POWER - Reactor hologram", "A spinning hologram of a reactor's sphere (after SDX2's military reactor): the core glows with the output and it fills with the fuel aboard, with output, load, battery and fuel time round it"),
        (PowerGrid, "POWER - Power distribution", "The orange power screen: the reactors' load and the batteries' charge as rings, the main bus and the batteries as relays, where the power goes (drives, RCS, life support, the rest), and the ship's picture with a marker on each power block"),
        (Master, "POWER - Master control (cyan)", "The cyan master control screen: the fusion reactor as a ring schematic (clamp modules lit green with its load, the injectors pulsing while it makes power), the reactor cycle's state (ONLINE, IDLE, HIGH LOAD, OVERLOAD, PENDING when it's off), live traces of the last minute of reactor output, bus load, battery flow and drive thrust, and the water and oxygen tanks"),
        (Master2, "POWER - Master control, detailed reactor (cyan)", "The master control screen with a detailed reactor drawing closer to the show: a glowing shell with a mesh band, injector housings top and bottom, a linked cage of clamps (green pads lit with its load) and a mirrored field of injector pods pulsing while it makes power"),
        // DRIVES
        (Fuel, "DRIVES - Fuel (simple)", "The drives' propellant (water on SDX2, hydrogen for hydrogen thrusters, power for ion and atmospheric ones): how full, how much, the burn at full thrust and how long it lasts, and the other water and hydrogen tanks"),
        (Drives, "DRIVES - Drive status (green)", "A panel for each main drive (SDX2 fusion drives, else the forward thrusters: thrust, force, burn or power draw, integrity, signature on SDX2), ring gauges, the batteries' charge and flow, and the drive core's thrust, drives lit and g"),
        (Reaction, "DRIVES - Reaction monitor", "A tall drive monitor: ladders for the reaction mass (water) and the batteries' charge, the reactor's output from blue to red, a blinking strip with the worst problem aboard, status lamps and a lamp per fusion drive"),
        (Feed, "DRIVES - Feed control (grey)", "The grey mass-feed slate with its red view above: Damage Control's picture of the ship in red with the drives marked, the burn and how long the water lasts at it, columns for water, oxygen, thrust and integrity, a flow tree from the tanks to each drive (its thrust) and to each water tank (its fill and stockpile), and lamps for lit drives, axis, damage and low water"),
        (FeedView, "DRIVES - Feed view (red)", "The red view from the feed slate on its own: Damage Control's picture of the ship in red with each drive boxed, white when lit and red when damaged"),
        // WEAPONS
        (Weapons, "WEAPONS - Weapon status", "The ship's guns (WeaponCore's PDCs, railguns and torpedo launchers, or vanilla turrets, guns, launchers and railguns): rounds and state for each, the guns tracking, the fire control, and a wireframe of the kinds aboard that turns into the railgun while one charges"),
        (Fire, "WEAPONS - Fire control", "The gold fire-control console: the hardpoints with their state, ammunition and heat gauges, the railguns' charge, ready lamps per kind, the torpedoes, the target's name, range and bearing, the target scope, and Damage Control's picture of the ship in gold with the guns marked"),
        (Railgun, "WEAPONS - Railgun", "A hologram of the railgun last charging: the coils and rails light up as it charges, with its round, power draw, heat, mount and target"),
        (Scope, "WEAPONS - Target scope", "The navy target scope on its own: two rings and a band that points at the locked target, the target as a dot where it lies from the nose, its name, range and bearing"),
        // NAV
        (Flight, "NAV - Flight (simple)", "Speed, gravity, thrust each way as acceleration, and how long and far to stop"),
        (Tunnel, "NAV - Approach tunnel", "Your flight path as frames flying past at your speed toward where you're heading, with speed, stopping distance and dampener, docking and gear lamps"),
        (Comms, "NAV - Comms", "The comms console: the ship's antennas, laser antennas and beacons on a patch bay with their range, the signals in range (distance and relation), the chat traffic, and a log of signals found and lost, links, docking and damage"),
        // AVIONICS
        (AviFlight, "AVIONICS - Flight", "Green cockpit flight panel: speed and gravity gauges round an attitude ball (level to the gravity, or the ecliptic in space), altitude and vertical speed, a heading strip, water and battery tubes, a compass with the contacts, reactor and bus load scales"),
        (AviDrives, "AVIONICS - Drives", "Green drives and power panel: a column per drive (thrust and integrity) with water and battery, a thrust ruler, the power table (reactor, batteries, solar, bus, water burn and endurance) and a five-minute power trace"),
        (AviSensors, "AVIONICS - Sensors", "Green sensors panel: a tilted radar plane with the contacts your antennas hear on stalks (friendly, neutral, hostile), an alert box with the nearest hostile's bearing, range and closing speed, the antennas, beacon and laser link, the locked target and a contact list"),
        (AviSystems, "AVIONICS - Systems", "Green systems panel: the power tree from the sources to the main bus to drives, RCS, life support and the rest, ship info (core, class, mass, blocks, damage, connector, gear), alerts, pressure and load dials, O2, water, ice, fuel, cargo and ammunition bars, and the event log"),
        (AviStrip, "AVIONICS - All four", "The four green avionics panels side by side, for a wide screen"),
        // COCKPIT
        (CkOhl, "COCKPIT - Overhead left", "The left overhead lamp bank: a key for each function aboard (lit on, dim off, red damaged), a toggle for each, the load and battery rings and level bars"),
        (CkOhr, "COCKPIT - Overhead right", "The right overhead bank: weapons, sensors and lights cautions, a lamp for each gun ready, the thrust each way as a keyboard, cargo, water and oxygen, speed"),
        (CkThrust, "COCKPIT - Thrust control", "Thruster control: the main drives and RCS groups as bars, the propellant and oxygen columns, the thrust wave and a column of figures for each thrust direction, pitch and yaw"),
        (CkTelemetry, "COCKPIT - Telemetry", "The candle chart of the power load (red while the batteries drain), the thrust history under it, and segment columns for water, oxygen, battery, cargo, hull, reactor and thrust"),
        (CkDock, "COCKPIT - Docking box", "The docking box: steer it onto the centre cross. It follows the locked target, else your drift; the stripes are your closing speed; it turns green with a connector in range"),
        (CkReticle, "COCKPIT - Reticle", "The reticle: rings that roll with the ship, a marker toward the target or your sideways motion, speed, function keys and dampener, gear and dock keys"),
        (CkBoard, "COCKPIT - Propulsion board (green)", "The green main propulsion controller: level ladders, sixteen system keys joined in pairs and the reactor, dampener, docking and fire control keys"),
        (CkScanner, "COCKPIT - Scanner station", "Active scanners: COM, FUS, SPL, RDL and LAN keys (cream while emitting), the half-life tables, sixteen system keys with how many are on, and four counters"),
        (CkColumns, "COCKPIT - Reserve columns", "Three tall columns for propellant, oxygen and battery (red when low), twelve system keys with how many are on, and a dial for the power load and thrust; for a tall screen"),
        (CkAll, "COCKPIT - Whole console", "The whole console from the cockpit, all eight screens in their places with the switch strips, for a tall screen"),
        // SERVICES
        (Life, "SERVICES - Life support (simple)", "Your suit (oxygen, energy, hydrogen), the seat, the rooms' air (vents), oxygen tanks and generators"),
        (Svc, "SERVICES - Services panel", "The long yellow-on-navy ship-services panel from the galley: lamps for vents and doors, fill squares, filling and draining arrows, module buttons, the services list, status dials, store cards, the ship's name and a list of the blocks that need attention"),
        (SvcAir, "SERVICES - Air and doors", "The air slider with the rooms and doors that need attention (leaking, thin air, off, open or moving), and how many are sealed and closed"),
        (SvcList, "SERVICES - List", "The services list in its bracket, the status pies, and what is filling or draining with its level"),
        (SvcTanks, "SERVICES - Tanks", "A card each for oxygen, water (or hydrogen), ice and battery with its history, a card for each tank that needs attention, and the totals under the ship's name"),
    };

    /// <summary>Every app: each console followed by its panels.</summary>
    public static readonly (string Key, string Label, string Tip)[] All = Panels.WithPanels(Consoles);

    public static bool Is(string key) => key != null && All.Any(a => a.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    // ------------------------------------------------------------------ reading the ship

    private sealed class Ship
    {
        public long Grid;
        public double ListsAt = -100, ReadAt = -100;
        public readonly List<MyCubeBlock> Blocks = new List<MyCubeBlock>();
        public string Name = "";
        // power (MW, MWh)
        public float BatStored, BatMax, BatIn, BatOut, ProdOut, ProdMax, ReactorOut, ReactorMax, SolarOut, SolarMax, OtherOut, OtherMax;
        public int Batteries, Reactors, Solars;
        // gas (L)
        public double Water, WaterCap, H2, H2Cap, O2, O2Cap, DriveRate;
        public int WaterTanks, H2Tanks, O2Tanks, Generators, GeneratorsOn, Vents, VentsSealed;
        public float VentMin = 1, VentAvg;
        // cargo (m³ shown as L, kg)
        public double CargoVol, CargoMax, AllVol, AllMax, CargoMass;
        public readonly List<(string Name, double Kg, double Amount)> Items = new List<(string, double, double)>();
        // damage
        public int Functional, Damaged, Broken;
        // flight (N along the seat's axes: +forward, -back, ...)
        public double ThrustFwd, ThrustBack, ThrustUp, ThrustDown, ThrustLeft, ThrustRight, ThrustStop;
        public int Connectors, ConnectorsLocked, Drives;
        /// <summary>Jump drives (vanilla; SDX2 has none) and their charge in MWh.</summary>
        public int Jumps, JumpsReady;
        public double JumpStored, JumpMax;
        /// <summary>The drive reader's view: the main drives and their propellant.</summary>
        public DriveStatus.Data D;
    }

    private static readonly Dictionary<long, Ship> ships = new Dictionary<long, Ship>();
    private static readonly Stopwatch clock = Stopwatch.StartNew();
    private static double Now => clock.Elapsed.TotalSeconds;
    private static readonly MyDefinitionId OxygenId = MyDefinitionId.Parse("MyObjectBuilder_GasProperties/Oxygen");
    private static readonly MyDefinitionId HydrogenId = MyDefinitionId.Parse("MyObjectBuilder_GasProperties/Hydrogen");

    private static Ship Read(MyCockpit seat)
    {
        var grid = seat.CubeGrid;
        if (!ships.TryGetValue(grid.EntityId, out var s))
        {
            if (ships.Count > 8) ships.Clear();
            ships[grid.EntityId] = s = new Ship { Grid = grid.EntityId };
        }
        double now = Now;
        if (now - s.ListsAt > 5)
        {
            s.ListsAt = now;
            s.Blocks.Clear();
            try
            {
                foreach (var g in MyCubeGridGroups.Static.Mechanical.GetGroup(grid)?.Nodes.Select(n => n.NodeData) ?? new[] { grid })
                    foreach (var b in g.GetFatBlocks()) s.Blocks.Add(b);
            }
            catch (Exception e) { Plugin.Log.Throttled("ship apps: block list failed: " + e.Message); }
            s.ReadAt = -100;
        }
        if (now - s.ReadAt > 1)
        {
            s.ReadAt = now;
            try { Sum(s, seat); } catch (Exception e) { Plugin.Log.Throttled("ship apps: reading the ship failed: " + e.Message); }
        }
        return s;
    }

    private static void Sum(Ship s, MyCockpit seat)
    {
        s.Name = seat.CubeGrid.DisplayName ?? "";
        s.BatStored = s.BatMax = s.BatIn = s.BatOut = s.ProdOut = s.ProdMax = s.ReactorOut = s.ReactorMax = s.SolarOut = s.SolarMax = s.OtherOut = s.OtherMax = 0;
        s.Batteries = s.Reactors = s.Solars = 0;
        s.Water = s.WaterCap = s.H2 = s.H2Cap = s.O2 = s.O2Cap = s.DriveRate = 0;
        s.WaterTanks = s.H2Tanks = s.O2Tanks = s.Generators = s.GeneratorsOn = s.Vents = s.VentsSealed = 0;
        s.VentMin = 1; s.VentAvg = 0;
        s.CargoVol = s.CargoMax = s.AllVol = s.AllMax = s.CargoMass = 0;
        s.Functional = s.Damaged = s.Broken = 0;
        s.ThrustFwd = s.ThrustBack = s.ThrustUp = s.ThrustDown = s.ThrustLeft = s.ThrustRight = s.ThrustStop = 0;
        s.Connectors = s.ConnectorsLocked = s.Drives = 0;
        var items = new Dictionary<MyDefinitionId, double>();
        var m = seat.WorldMatrix;
        var vel = TrueVelocity.Of(seat.CubeGrid);
        Vector3D stopDir = vel.LengthSquared() > 0.01 ? -Vector3D.Normalize(vel) : Vector3D.Zero;
        float ventSum = 0;

        foreach (var b in s.Blocks)
        {
            if (b == null || b.Closed) continue;
            if (b is MyTerminalBlock tb)
            {
                s.Functional++;
                if (!b.IsFunctional) s.Broken++;
                else if (b.SlimBlock != null && b.SlimBlock.Integrity < b.SlimBlock.MaxIntegrity - 0.01f) s.Damaged++;
            }
            if (!b.IsFunctional) continue;
            switch (b)
            {
                case IMyBatteryBlock bat:
                    s.Batteries++;
                    s.BatStored += bat.CurrentStoredPower; s.BatMax += bat.MaxStoredPower;
                    s.BatIn += bat.CurrentInput; s.BatOut += bat.CurrentOutput;
                    s.ProdMax += bat.Enabled ? bat.MaxOutput : 0;
                    break;
                case Sandbox.ModAPI.Ingame.IMyJumpDrive jd:
                    s.Jumps++;
                    s.JumpStored += jd.CurrentStoredPower; s.JumpMax += jd.MaxStoredPower;
                    if (jd.Status == Sandbox.ModAPI.Ingame.MyJumpDriveStatus.Ready) s.JumpsReady++;
                    break;
                case IMyReactor r:
                    s.Reactors++;
                    s.ReactorOut += r.CurrentOutput; s.ReactorMax += r.Enabled ? r.MaxOutput : 0;
                    break;
                case IMySolarPanel sp:
                    s.Solars++;
                    s.SolarOut += sp.CurrentOutput; s.SolarMax += sp.MaxOutput;
                    break;
                case IMyPowerProducer pp:
                    s.OtherOut += pp.CurrentOutput; s.OtherMax += pp.Enabled ? pp.MaxOutput : 0;
                    break;
            }
            if (b is IMyGasTank tank)
            {
                double cap = tank.Capacity, fill = cap * tank.FilledRatio;
                switch (GasOf(b))
                {
                    case "Water": s.Water += fill; s.WaterCap += cap; s.WaterTanks++; break;
                    case "Hydrogen": s.H2 += fill; s.H2Cap += cap; s.H2Tanks++; break;
                    case "Oxygen": s.O2 += fill; s.O2Cap += cap; s.O2Tanks++; break;
                }
            }
            if (b is IMyGasGenerator gen) { s.Generators++; if (gen.Enabled && gen.IsWorking) s.GeneratorsOn++; }
            if (b is IMyAirVent vent)
            {
                s.Vents++;
                VentRoom.Read(vent, out bool airtight, out float o);
                if (airtight) s.VentsSealed++;
                ventSum += o;
                s.VentMin = Math.Min(s.VentMin, o);
            }
            if (b is IMyShipConnector con) { s.Connectors++; if (con.Status == MyShipConnectorStatus.Connected) s.ConnectorsLocked++; }
            if (b is IMyThrust thr && thr.IsWorking)
            {
                double f = thr.MaxEffectiveThrust;
                // a thruster pushes the ship away from its flame (the block's forward is the flame's side)
                Vector3D push = thr.WorldMatrix.Backward;
                s.ThrustFwd += f * Math.Max(0, Vector3D.Dot(push, m.Forward));
                s.ThrustBack += f * Math.Max(0, Vector3D.Dot(push, m.Backward));
                s.ThrustUp += f * Math.Max(0, Vector3D.Dot(push, m.Up));
                s.ThrustDown += f * Math.Max(0, Vector3D.Dot(push, m.Down));
                s.ThrustLeft += f * Math.Max(0, Vector3D.Dot(push, m.Left));
                s.ThrustRight += f * Math.Max(0, Vector3D.Dot(push, m.Right));
                if (stopDir != Vector3D.Zero) s.ThrustStop += f * Math.Max(0, Vector3D.Dot(push, stopDir));
            }
            if (b.HasInventory)
            {
                bool cargo = b is IMyCargoContainer;
                for (int i = 0; i < b.InventoryCount; i++)
                {
                    if (!(b.GetInventory(i) is VRage.Game.Entity.MyInventoryBase ib) || !(ib is Sandbox.Game.MyInventory inv)) continue;
                    double vol = (double)inv.CurrentVolume, max = (double)inv.MaxVolume;
                    s.AllVol += vol; s.AllMax += max;
                    if (cargo) { s.CargoVol += vol; s.CargoMax += max; }
                    s.CargoMass += (double)inv.CurrentMass;
                    foreach (var it in inv.GetItems())
                    {
                        var id = it.Content.GetId();
                        items.TryGetValue(id, out double a);
                        items[id] = a + (double)it.Amount;
                    }
                }
            }
        }
        s.ProdOut = s.BatOut + s.ReactorOut + s.SolarOut + s.OtherOut;
        s.ProdMax += s.ReactorMax + s.SolarMax + s.OtherMax;
        s.VentAvg = s.Vents > 0 ? ventSum / s.Vents : 0;
        // the main drives and what they burn (SDX2's fusion drives, else the forward thrusters)
        s.D = DriveStatus.Read(seat.CubeGrid);
        s.Drives = s.D.DriveCount;
        s.DriveRate = s.D.BurnMax;

        s.Items.Clear();
        foreach (var kv in items)
        {
            string name = kv.Key.SubtypeName;
            double kg = kv.Value;
            try
            {
                var def = MyDefinitionManager.Static.GetPhysicalItemDefinition(kv.Key);
                if (def != null) { name = def.DisplayNameText ?? name; kg = kv.Value * def.Mass; }
            }
            catch { }
            if (kv.Key.TypeId == typeof(MyObjectBuilder_Ore) && !name.EndsWith("Ore") && name != "Ice" && name != "Stone" && name != "Scrap") name += " Ore";
            s.Items.Add((name, kg, kv.Value));
        }
        s.Items.Sort((a, b) => b.Kg.CompareTo(a.Kg));
    }

    /// <summary>The jump drives' charge, and how many are ready to jump.</summary>
    private static void JumpBar(Card card, Ship s)
    {
        double j = Frac(s.JumpStored, s.JumpMax);
        card.Bar("Jump (" + s.Jumps + ")", s.JumpsReady > 0 ? Pct(j) + ", " + (s.JumpsReady == s.Jumps ? "ready" : s.JumpsReady + " ready") : Pct(j) + ", charging",
                 j, s.JumpsReady > 0 ? Good : (Color?)null);
    }

    /// <summary>The drives' propellant tanks: name, litres and capacity (electric drives: water, else hydrogen tanks).</summary>
    private static (string Name, double Amt, double Cap) PropTanks(Ship s)
    {
        string gas = s.D?.PropGas;
        if (gas == null) gas = s.WaterCap > 0 ? "Water" : "Hydrogen";
        if (gas == "Water") return ("Water", s.Water, s.WaterCap);
        if (gas == "Hydrogen") return ("Hydrogen", s.H2, s.H2Cap);
        return (gas, s.D?.WaterL ?? 0, s.D != null && s.D.Water > 0 ? s.D.WaterL / s.D.Water : 0);
    }

    /// <summary>
    /// An airlock: a door-type block whose subtype says airlock (SDX2's sdx_airlock* blocks are advanced doors). The screens
    /// count airlocks apart from doors.
    /// </summary>
    internal static bool IsAirlock(MyCubeBlock b) =>
        b is Sandbox.ModAPI.Ingame.IMyDoor && (b.BlockDefinition?.Id.SubtypeName ?? "").IndexOf("airlock", StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>The gas a tank holds: its definition's, else from its name (SDX2's water tanks are oxygen-tank blocks).</summary>
    internal static string GasOf(MyCubeBlock b)
    {
        string sub = b.BlockDefinition?.Id.SubtypeName ?? "";
        if (sub.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0) return "Water";
        if (b.BlockDefinition is MyGasTankDefinition gd) return gd.StoredGasId.SubtypeName;
        return "";
    }

    // ------------------------------------------------------------------ drawing

    private static readonly Color Warn = new Color(255, 90, 60), Good = new Color(110, 220, 120);
    internal static Color WarnColour => Warn;
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>A card: a title bar and rows of label / value, some with a bar under them.</summary>
    /// <summary>
    /// A plain readout screen: a title bar and labelled rows. The rows fit the screen's shape: side by side where they
    /// fit, the label above its value on narrow screens, and two or three columns on short wide ones.
    /// </summary>
    private sealed class Card
    {
        // a character's width for a line of 1 px: the label font (an average) and Monospace
        private const float Lw = 0.56f, Mw = 0.65f;
        private readonly VdCanvas c;
        private readonly float W, pad, rowH, colW, px, top;
        private readonly int perCol;
        private float at;

        public Card(VdCanvas c, float w, float h, string title, string right, int rows)
        {
            this.c = c; W = w;
            pad = Math.Max(3, Math.Min(w, h * 2) / 40);
            float titleH = Math.Max(11, Math.Min(h / 9, w / 6));
            c.Rect(0, 0, w, titleH, VdTheme.A(VdTheme.Main, 0.18f));
            c.Rect(0, titleH - Math.Max(1, h / 200), w, Math.Max(1, h / 200), VdTheme.A(VdTheme.Main, 0.6f));
            float tpx = Math.Min(titleH * 0.6f, (w - 2 * pad) / (Math.Max(1, title.Length) * 0.65f));
            c.Text(title, pad, (titleH - tpx) / 2, tpx, VdTheme.Main, Align.Left, false);
            float rpx = tpx * 0.8f;
            int room = (int)((w - 3 * pad - title.Length * 0.65f * tpx) / (rpx * Lw));
            if (!string.IsNullOrEmpty(right) && room >= 6) c.Text(Clip(right, Math.Min(22, room)), w - pad, (titleH - rpx) / 2, rpx, VdTheme.Dim, Align.Right, false);
            top = titleH + Math.Min(pad, h / 60) * 0.6f;
            float avail = h - top - 1;
            rows = Math.Max(1, rows);
            int cols = 1;
            if (avail / rows < 15 && w >= 400) cols = Math.Max(1, Math.Min(Math.Min(3, (int)(w / 200)), (int)Math.Ceiling(rows * 15 / avail)));
            perCol = (rows + cols - 1) / cols;
            colW = w / cols;
            rowH = avail / perCol;
            px = Math.Min(rowH * 0.66f, Math.Max(Math.Min(h / 13, colW / 17), 10));
        }

        public void Row(string label, string value, Color? col = null) => Bar(label, value, double.NaN, col);

        /// <summary>A row with a bar along its bottom: frac 0-1 (NaN: no bar).</summary>
        public void Bar(string label, string value, double frac, Color? col = null)
        {
            int i = (int)at;
            float x = (i / perCol) * colW, y = top + (at - (i / perCol) * perCol) * rowH;
            at += 1;
            label = label ?? ""; value = value ?? "";
            var vc = col ?? VdTheme.Text;
            float inner = colW - 2 * pad;
            bool bar = !double.IsNaN(frac);
            float bh = bar ? Math.Max(2, rowH * 0.12f) : 0;
            float lw = label.Length * Lw, vw = value.Length * Mw;
            // one line, shrunk a little if need be
            float one = Math.Min(px, inner / Math.Max(1, lw + vw + 0.8f));
            if (one >= px * 0.72f || rowH < 19)
            {
                float ty = y + (rowH - bh - one) / 2;
                c.Text(label, x + pad, ty, one, VdTheme.Dim, Align.Left, false);
                c.Text(value, x + colW - pad, ty, one, vc, Align.Right, true);
            }
            else
            {
                // the label above its value; a "now / most" value may take a line each
                int cut = value.IndexOf(" / ", StringComparison.Ordinal);
                bool split = cut > 0 && inner / vw < 9 && rowH >= 30;
                string v1 = split ? value.Substring(0, cut) : value, v2 = split ? "/ " + value.Substring(cut + 3) : null;
                int lines = split ? 3 : 2;
                float tall = Math.Min(px, (rowH - bh - 2) / (lines * 1.08f));
                float lpx = Math.Min(tall, inner / Math.Max(1, lw));
                float vpx = Math.Min(tall, inner / Math.Max(1, Math.Max(v1.Length, v2?.Length ?? 0) * Mw));
                float ty = y + Math.Max(0, (rowH - bh - lpx - vpx * (lines - 1) * 1.05f) / 2);
                c.Text(label, x + pad, ty, lpx, VdTheme.Dim, Align.Left, false);
                c.Text(v1, x + colW - pad, ty + lpx * 1.02f, vpx, vc, Align.Right, true);
                if (v2 != null) c.Text(v2, x + colW - pad, ty + lpx * 1.02f + vpx * 1.05f, vpx, vc, Align.Right, true);
            }
            if (bar)
            {
                float by = y + rowH - bh - 1;
                c.Rect(x + pad, by, inner, bh, VdTheme.A(VdTheme.Dim, 0.35f));
                c.Rect(x + pad, by, inner * (float)Math.Max(0, Math.Min(1, frac)), bh, col ?? VdTheme.Main);
            }
        }

        public void Gap() { if (colW >= W) at += 0.5f; }
    }

    private static string Clip(string s, int n) => s.Length > n ? s.Substring(0, n - 1) + "…" : s;
    private static string Pct(double f) => double.IsNaN(f) ? "--" : (f * 100).ToString("0", C) + "%";
    private static double Frac(double a, double b) => b > 0 ? a / b : double.NaN;
    private static Color Level(double f, double warn = 0.2) => double.IsNaN(f) ? VdTheme.Text : f < warn ? Warn : VdTheme.Text;

    private static string MW(double mw) => mw >= 1 ? mw.ToString("0.00", C) + " MW" : (mw * 1000).ToString("0", C) + " kW";
    private static string MWh(double mwh) => mwh >= 1 ? mwh.ToString("0.00", C) + " MWh" : (mwh * 1000).ToString("0", C) + " kWh";

    private static string Litres(double l)
    {
        if (l >= 1e6) return (l / 1e6).ToString("0.00", C) + " ML";
        if (l >= 1e4) return (l / 1000).ToString("0.0", C) + " kL";
        return l.ToString("#,0", C) + " L";
    }

    private static string Kg(double kg)
    {
        if (kg >= 1e6) return (kg / 1e6).ToString("0.00", C) + " kt";
        if (kg >= 1e4) return (kg / 1000).ToString("0.0", C) + " t";
        return kg.ToString("#,0", C) + " kg";
    }

    private static string Speed(double ms) => ms < 1000 ? ms.ToString("0.0", C) + " m/s" : (ms / 1000).ToString("0.00", C) + " km/s";
    private static string Dist(double m) => m < 1000 ? m.ToString("0", C) + " m" : m < 1e6 ? (m / 1000).ToString("0.0", C) + " km" : (m / 1e6).ToString("0.00", C) + " Mm";

    private static string Time(double s)
    {
        if (double.IsNaN(s) || double.IsInfinity(s) || s < 0) return "--";
        if (s < 60) return s.ToString("0", C) + " s";
        if (s < 3600) return ((int)(s / 60)).ToString(C) + " m " + ((int)(s % 60)).ToString("00", C) + " s";
        if (s < 360000) return ((int)(s / 3600)).ToString(C) + " h " + ((int)(s % 3600 / 60)).ToString("00", C) + " m";
        return "days";
    }

    private static string Accel(double n, double kg) => kg > 0 ? (n / kg).ToString(n / kg < 10 ? "0.00" : "0.0", C) + " m/s²" : "--";

    /// <summary>The console-style apps, which paint their own full-screen colour (the Background setting sets how solid it is, in place of the screen's backing).</summary>
    public static bool OwnBackdrop(string key) =>
        Panels.ByKey(key) != null ||
        key == Reactor || key == ReactorHolo || key == Console || key == ConsolePower || key == Tunnel || key == Drives ||
        key == Weapons || key == Railgun || key == Comms || key == Reaction || key == Hull || key == PowerGrid || key == Master || key == Master2 || key == Fire || key == Scope || key == Feed || key == FeedView || key == Svc || key == SvcAir || key == SvcList || key == SvcTanks || key == AviFlight || key == AviDrives || key == AviSensors || key == AviSystems || key == AviStrip ||
        key == CkOhl || key == CkOhr || key == CkThrust || key == CkTelemetry || key == CkDock || key == CkReticle || key == CkBoard || key == CkScanner || key == CkAll || key == CkColumns;

    /// <summary>Draws one of the apps into a W x H screen.</summary>
    public static void Draw(VdCanvas c, MyCockpit seat, string key, float W, float H)
    {
        if (seat?.CubeGrid == null) return;
        var paint = ReactorApp.Vd(c, W, H);
        var box = new RectangleF(0, 0, W, H);
        var panel = Panels.ByKey(key);
        if (panel != null) { paint = Panels.Zoom(paint, panel, box, out box); key = panel.ParentKey; }
        if (key.Equals(Reactor, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawVd(c, seat, W, H); return; }
        if (key.Equals(ReactorHolo, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawVd(c, seat, W, H, true); return; }
        if (key.Equals(Console, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 0); return; }
        if (key.Equals(ConsolePower, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 1); return; }
        if (key.Equals(Tunnel, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 2); return; }
        if (key.Equals(Drives, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 3); return; }
        if (key.Equals(Weapons, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 4); return; }
        if (key.Equals(Railgun, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 5); return; }
        if (key.Equals(Comms, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 6); return; }
        if (key.Equals(Reaction, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 7); return; }
        if (key.Equals(Hull, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 8); return; }
        if (key.Equals(PowerGrid, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 9); return; }
        if (key.Equals(Master, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 10); return; }
        if (key.Equals(Master2, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 11); return; }
        if (key.Equals(Fire, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 12); return; }
        if (key.Equals(Scope, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 13); return; }
        if (key.Equals(Feed, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 14); return; }
        if (key.Equals(FeedView, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 15); return; }
        if (key.Equals(Svc, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 16); return; }
        if (key.Equals(SvcAir, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 17); return; }
        if (key.Equals(SvcList, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 18); return; }
        if (key.Equals(SvcTanks, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 19); return; }
        if (key.Equals(AviFlight, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 20); return; }
        if (key.Equals(AviDrives, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 21); return; }
        if (key.Equals(AviSensors, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 22); return; }
        if (key.Equals(AviSystems, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 23); return; }
        if (key.Equals(AviStrip, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 24); return; }
        if (key.Equals(CkOhl, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 25); return; }
        if (key.Equals(CkOhr, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 26); return; }
        if (key.Equals(CkThrust, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 27); return; }
        if (key.Equals(CkTelemetry, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 28); return; }
        if (key.Equals(CkDock, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 29); return; }
        if (key.Equals(CkReticle, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 30); return; }
        if (key.Equals(CkBoard, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 31); return; }
        if (key.Equals(CkScanner, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 32); return; }
        if (key.Equals(CkAll, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 33); return; }
        if (key.Equals(CkColumns, StringComparison.OrdinalIgnoreCase)) { ReactorApp.DrawConsoleVd(paint, seat, box, 34); return; }
        var s = Read(seat);
        var ctrl = (Sandbox.ModAPI.IMyShipController)seat;
        switch (key.ToLowerInvariant())
        {
            case Status: DrawStatus(c, s, ctrl, W, H); break;
            case Power: DrawPower(c, s, W, H); break;
            case Fuel: DrawFuel(c, s, ctrl, W, H); break;
            case Life: DrawLife(c, s, seat, W, H); break;
            case Cargo: DrawCargo(c, s, ctrl, W, H); break;
            case Flight: DrawFlight(c, s, ctrl, W, H); break;
        }
    }

    private static double Mass(Sandbox.ModAPI.IMyShipController ctrl)
    {
        try { return ctrl.CalculateShipMass().PhysicalMass; } catch { return 0; }
    }

    private static void DrawStatus(VdCanvas c, Ship s, Sandbox.ModAPI.IMyShipController ctrl, float W, float H)
    {
        var card = new Card(c, W, H, "STATUS", s.Name, s.Jumps > 0 ? 10 : 9);
        double speed = TrueVelocity.Of(ctrl.CubeGrid).Length(), g = ctrl.GetNaturalGravity().Length() / 9.81;
        card.Row("Speed", Speed(speed));
        card.Row("Mass", Kg(Mass(ctrl)));
        double bat = Frac(s.BatStored, s.BatMax);
        card.Bar("Power", s.BatMax > 0 ? "Batteries " + Pct(bat) : MW(s.ProdOut) + " / " + MW(s.ProdMax), s.BatMax > 0 ? bat : Frac(s.ProdOut, s.ProdMax), s.BatMax > 0 ? Level(bat) : (Color?)null);
        // the drives' propellant (water on SDX2, hydrogen for hydrogen thrusters); electric drives: whichever tanks there are
        var (pn, pa, pc) = PropTanks(s);
        double water = Frac(pa, pc);
        card.Bar(pn, pc > 0 ? Pct(water) : "No tanks", water, Level(water));
        double o2 = Frac(s.O2, s.O2Cap);
        card.Bar("Oxygen", s.O2Cap > 0 ? Pct(o2) : "No tanks", o2, Level(o2));
        double cargo = Frac(s.CargoVol, s.CargoMax);
        card.Bar("Cargo", s.CargoMax > 0 ? Pct(cargo) : "No containers", cargo, cargo > 0.95 ? Warn : (Color?)null);
        string dmg = s.Broken > 0 ? s.Broken + " not working" + (s.Damaged > 0 ? ", " + s.Damaged + " damaged" : "") : s.Damaged > 0 ? s.Damaged + " damaged" : "All blocks fine";
        card.Row("Damage", dmg, s.Broken > 0 ? Warn : s.Damaged > 0 ? new Color(255, 190, 80) : Good);
        card.Row("Dampeners", ctrl.DampenersOverride ? "On" : "Off", ctrl.DampenersOverride ? (Color?)null : new Color(255, 190, 80));
        if (s.Jumps > 0) JumpBar(card, s);
        card.Row(g > 0.01 ? "Gravity" : "Docked", g > 0.01 ? g.ToString("0.00", C) + " g" + (s.ConnectorsLocked > 0 ? ", docked" : "")
                 : s.Connectors == 0 ? "No connectors" : s.ConnectorsLocked > 0 ? "Yes (" + s.ConnectorsLocked + ")" : "No");
    }

    private static void DrawPower(VdCanvas c, Ship s, float W, float H)
    {
        var card = new Card(c, W, H, "POWER", s.Name, 8);
        double bat = Frac(s.BatStored, s.BatMax);
        card.Bar("Load", MW(s.ProdOut) + " / " + MW(s.ProdMax), Frac(s.ProdOut, s.ProdMax), Frac(s.ProdOut, s.ProdMax) > 0.9 ? Warn : (Color?)null);
        if (s.Batteries > 0)
        {
            card.Bar("Batteries (" + s.Batteries + ")", MWh(s.BatStored) + "  " + Pct(bat), bat, Level(bat));
            card.Row("Charging", MW(s.BatIn));
            card.Row("Discharging", MW(s.BatOut));
            double net = s.BatOut - s.BatIn;
            card.Row(net > 0.0001 ? "Empty in" : "Full in", net > 0.0001 ? Time(s.BatStored / net * 3600) : s.BatIn - s.BatOut > 0.0001 ? Time((s.BatMax - s.BatStored) / (s.BatIn - s.BatOut) * 3600) : "--",
                     net > 0.0001 && s.BatStored / net * 3600 < 600 ? Warn : (Color?)null);
        }
        else card.Row("Batteries", "None");
        card.Row("Reactors (" + s.Reactors + ")", s.Reactors > 0 ? MW(s.ReactorOut) + " / " + MW(s.ReactorMax) : "None");
        card.Row("Solar (" + s.Solars + ")", s.Solars > 0 ? MW(s.SolarOut) + " / " + MW(s.SolarMax) : "None");
        if (s.OtherMax > 0) card.Row("Other", MW(s.OtherOut) + " / " + MW(s.OtherMax));
    }

    private static void DrawFuel(VdCanvas c, Ship s, Sandbox.ModAPI.IMyShipController ctrl, float W, float H)
    {
        var card = new Card(c, W, H, "FUEL", s.Name, s.Jumps > 0 ? 8 : 7);
        var d = s.D;
        string kind = d == null || d.DriveCount == 0 ? "" : d.Sdx ? " fusion" : " " + (d.Drives.Count > 0 ? d.Drives[0].Type.ToLowerInvariant() : "");
        card.Row("Drives", s.Drives > 0 ? s.Drives + kind : "None");
        if (d != null && d.Electric)
        {
            // electric drives: no propellant, the power they draw instead
            card.Row("Full thrust draws", d.DrawMax > 0 ? MW(d.DrawMax) : "--");
            card.Row("Power now", MW(s.ProdOut) + " / " + MW(s.ProdMax));
        }
        else
        {
            var (pn, pa, pc) = PropTanks(s);
            double f = Frac(pa, pc);
            card.Bar(pn + " (" + (pn == "Water" ? s.WaterTanks : pn == "Hydrogen" ? s.H2Tanks : 0) + " tanks)", pc > 0 ? Litres(pa) + "  " + Pct(f) : "No tanks", f, Level(f));
            card.Row("Capacity", pc > 0 ? Litres(pc) : "--");
            if (s.DriveRate > 0)
            {
                card.Row("Full thrust burns", Litres(s.DriveRate) + "/s");
                card.Row("Full thrust for", Time(pa / s.DriveRate), pa / s.DriveRate < 120 ? Warn : (Color?)null);
            }
            else { card.Row("Full thrust burns", "--"); card.Row("Full thrust for", "--"); }
        }
        // the other fuel tanks aboard
        if (s.WaterCap > 0 && (d == null || d.PropGas != "Water"))
        {
            double w = Frac(s.Water, s.WaterCap);
            card.Bar("Water (" + s.WaterTanks + ")", Litres(s.Water) + "  " + Pct(w), w, Level(w));
        }
        if (d == null || d.PropGas != "Hydrogen")
        {
            double h2 = Frac(s.H2, s.H2Cap);
            card.Bar("Hydrogen (" + s.H2Tanks + ")", s.H2Cap > 0 ? Litres(s.H2) + "  " + Pct(h2) : "No tanks", h2, Level(h2));
        }
        if (s.Jumps > 0) JumpBar(card, s);
    }

    private static void DrawLife(VdCanvas c, Ship s, MyCockpit seat, float W, float H)
    {
        var card = new Card(c, W, H, "LIFE SUPPORT", s.Name, 8);
        var me = MySession.Static?.LocalCharacter as VRage.Game.ModAPI.IMyCharacter;
        if (me != null)
        {
            double o = me.GetSuitGasFillLevel(OxygenId), e = me.SuitEnergyLevel, h = me.GetSuitGasFillLevel(HydrogenId);
            card.Bar("Suit oxygen", Pct(o), o, Level(o, 0.25));
            card.Bar("Suit energy", Pct(e), e, Level(e, 0.25));
            card.Bar("Suit hydrogen", Pct(h), h, Level(h, 0.1));
        }
        else { card.Row("Suit", "--"); card.Gap(); card.Gap(); }
        try
        {
            float seatO2 = seat.OxygenFillLevel;
            card.Row("Seat air", seat.BlockDefinition is MyCockpitDefinition cd && cd.IsPressurized ? Pct(seatO2) : "Open seat");
        }
        catch { card.Row("Seat air", "--"); }
        card.Row("Rooms", s.Vents == 0 ? "No vents" : s.VentsSealed + "/" + s.Vents + " sealed, air " + Pct(s.VentAvg),
                 s.Vents > 0 && s.VentMin < 0.5f ? Warn : (Color?)null);
        double o2 = Frac(s.O2, s.O2Cap);
        card.Bar("Oxygen tanks (" + s.O2Tanks + ")", s.O2Cap > 0 ? Litres(s.O2) + "  " + Pct(o2) : "None", o2, Level(o2));
        card.Row("O2/H2 generators", s.Generators == 0 ? "None" : s.GeneratorsOn + "/" + s.Generators + " working");
    }

    private static void DrawCargo(VdCanvas c, Ship s, Sandbox.ModAPI.IMyShipController ctrl, float W, float H)
    {
        int rows = 9;
        var card = new Card(c, W, H, "CARGO", s.Name, rows);
        double f = Frac(s.CargoVol, s.CargoMax);
        card.Bar("Containers", s.CargoMax > 0 ? Litres(s.CargoVol * 1000) + " / " + Litres(s.CargoMax * 1000) : "None", f, f > 0.95 ? Warn : (Color?)null);
        card.Row("All inventories", Pct(Frac(s.AllVol, s.AllMax)) + "  " + Kg(s.CargoMass));
        int n = 0;
        foreach (var it in s.Items)
        {
            if (n++ >= rows - 2) break;
            card.Row(Clip(it.Name, 20), Kg(it.Kg));
        }
        if (s.Items.Count == 0) card.Row("Aboard", "Nothing");
    }

    private static void DrawFlight(VdCanvas c, Ship s, Sandbox.ModAPI.IMyShipController ctrl, float W, float H)
    {
        var card = new Card(c, W, H, "FLIGHT", s.Name, 9);
        double mass = Mass(ctrl), speed = TrueVelocity.Of(ctrl.CubeGrid).Length();
        var grav = ctrl.GetNaturalGravity();
        double g = grav.Length();
        card.Row("Speed", Speed(speed));
        card.Row("Gravity", g > 0.01 ? (g / 9.81).ToString("0.00", C) + " g" : "None");
        card.Row("Forward", Accel(s.ThrustFwd, mass));
        card.Row("Back", Accel(s.ThrustBack, mass));
        double upNet = mass > 0 ? s.ThrustUp / mass - g : 0;
        card.Row("Up", Accel(s.ThrustUp, mass) + (g > 0.01 ? (upNet < 0 ? "  CAN'T LIFT" : "") : ""), g > 0.01 && upNet < 0 ? Warn : (Color?)null);
        card.Row("Down", Accel(s.ThrustDown, mass));
        card.Row("Sideways", Accel(Math.Min(s.ThrustLeft, s.ThrustRight), mass));
        double a = mass > 0 ? s.ThrustStop / mass : 0;
        bool moving = speed > 0.5;
        card.Row("Stop in", !moving ? "Stopped" : a > 0.01 ? Time(speed / a) : "Can't (no thrust that way)", moving && a <= 0.01 ? Warn : (Color?)null);
        card.Row("Stopping distance", !moving ? "--" : a > 0.01 ? Dist(speed * speed / (2 * a)) : "--");
    }
}
