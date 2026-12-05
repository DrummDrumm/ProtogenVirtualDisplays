using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Cube;
using Sandbox.ModAPI.Ingame;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The drive status screen, after the green engineering screens in The Expanse: six ring gauges, a panel for each main
/// drive (a schematic, thrust, force, burn or power draw, integrity and signature or type), the batteries' charge and
/// flow, and the drive core status (all drives' thrust, how many are lit, the g they give). Read from the grid the screen
/// is on and anything on it by rotors and pistons.
/// The main drives: SDX2's fusion drives when the ship has any (models, water burn and signature from the SDX2 Tools
/// sheet); otherwise the thrusters pushing the ship forward (vanilla or modded: ion, atmospheric, hydrogen...), with the
/// fuel and burn from their own definitions. The propellant is what those drives burn (water, hydrogen), or none when
/// they run on power. Every app that shows drives or reaction mass reads these.
/// </summary>
internal static class DriveStatus
{
    // ------------------------------------------------------------------ reading the ship

    /// <summary>One drive panel: a drive, or drives of one model when there are more than four.</summary>
    internal sealed class Drive
    {
        public string Title = "", Make = "", Model = "", Size = "";
        public int Count, Lit, On, First, Last;
        public long Id;
        /// <summary>Thrust in use, 0-1 of what it can give.</summary>
        public float Thr, Integ = 1;
        /// <summary>N, now and the most.</summary>
        public double Force, Max;
        /// <summary>Water, L/s now; NaN when the model isn't known.</summary>
        public double Burn;
        public float Weight;
        public bool Aligned = true;
        /// <summary>FUSION, ION, ATMO, H2 or the definition's own type.</summary>
        public string Type = "";
        /// <summary>Runs on power (no propellant); Draw is the MW it draws now.</summary>
        public bool Electric;
        public double Draw;
    }

    internal sealed class Bat { public string Name; public float Charge; public float Flow; }

    internal sealed class Data
    {
        public double ListsAt = -100, ReadAt = -100;
        public readonly List<MyCubeBlock> Blocks = new List<MyCubeBlock>();
        public readonly List<Drive> Drives = new List<Drive>();
        public readonly List<Bat> Bats = new List<Bat>();
        public int DriveCount, DrivesLit;
        public float Pwr = float.NaN, Reac = float.NaN, Water = float.NaN, O2 = float.NaN, Thr, Integ = float.NaN;
        public double Force, Max, Mass, Burn;
        public float Stored, StoredMax, FlowMax;
        public bool HasWater;
        /// <summary>Litres aboard; drives damaged, not lined up with the cockpit, and switched on.</summary>
        public double WaterL, O2L;
        public int DrivesDamaged, DrivesOffAxis, DrivesOn;
        /// <summary>SDX2's fusion drives aboard (their models, signature and the one-axis rule apply).</summary>
        public bool Sdx;
        /// <summary>The gas the main drives burn ("Water", "Hydrogen", a modded gas), null when they run on power.
        /// Water, WaterL and HasWater are this propellant's tanks (for electric drives: HasWater = there is power).</summary>
        public string PropGas = "Water";
        /// <summary>Its short label: H2O, H2, the gas's name, or BAT for electric drives (Water is then the batteries' charge).</summary>
        public string Prop = "H2O";
        public bool Electric => PropGas == null;
        /// <summary>MW the electric main drives draw now.</summary>
        public double Draw;
        /// <summary>At full thrust: L/s of propellant the drives burn, MW the electric ones draw.</summary>
        public double BurnMax, DrawMax;
        /// <summary>The propellant's name for text: Water, Hydrogen, a modded gas's name, Power.</summary>
        public string PropName => PropGas == null ? "Power" : PropGas;
    }

    /// <summary>Main drive blocks of every ship read (for the other readers' "is it a drive" checks).</summary>
    private static readonly HashSet<long> mainIds = new HashSet<long>();

    /// <summary>Whether a block is one of its ship's main drives (DriveStatus.Read on that ship first).</summary>
    internal static bool IsDrive(MyCubeBlock b) =>
        b is IMyThrust && (mainIds.Contains(b.EntityId) || (b.BlockDefinition?.Id.SubtypeName ?? "").StartsWith("sdx_drive", StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a tank holds the main drives' propellant.</summary>
    internal static bool IsProp(Data d, MyCubeBlock b) => d.PropGas != null && b is IMyGasTank && ShipApps.GasOf(b) == d.PropGas;

    /// <summary>A gas's short label.</summary>
    internal static string GasLabel(string gas) => gas == null ? "PWR" : gas == "Water" ? "H2O" : gas == "Hydrogen" ? "H2" : gas == "Oxygen" ? "O2"
        : gas.Length > 4 ? gas.Substring(0, 4).ToUpperInvariant() : gas.ToUpperInvariant();

    /// <summary>The SDX2 drives: subtype key (make + size) → model, water L/s at full thrust, signal weight.</summary>
    private static readonly Dictionary<string, (string Model, double Fuel, float Weight)> Models = new Dictionary<string, (string, double, float)>(StringComparer.OrdinalIgnoreCase)
    {
        ["Civilian3x3"] = ("ROCKHOPPER", 7.69, 1), ["Civilian5x5"] = ("ESQUIBLE", 17.05, 2), ["Civilian7x7"] = ("SOLOMON", 37.69, 4),
        ["Industrial7x7"] = ("CANTERBURY", 55.77, 4), ["Industrial9x9"] = ("SCOPULI", 96.15, 6),
        ["OpaMilitary3x3"] = ("MICHIO", 10.26, 1), ["OpaMilitary5x5"] = ("KAMINA", 17.95, 2), ["OpaMilitary7x7"] = ("GATAMANG", 32.05, 4),
        ["McrnMilitary3x3"] = ("MORRIGAN", 10.9, 1), ["McrnMilitary5x5"] = ("TACHI", 20, 2), ["McrnMilitary7x7"] = ("SCIROCCO", 35.9, 4),
        ["UnnMilitary3x3"] = ("PHANTOM", 12.18, 1), ["UnnMilitary5x5"] = ("LEONIDAS", 22.44, 2), ["UnnMilitary7x7"] = ("XERXES", 41.03, 4),
    };

    private static (string Make, string Model, string Size, double Fuel, float Weight) Model(string sub)
    {
        string key = sub.Substring("sdx_drive".Length);
        if (key.EndsWith("Mes", StringComparison.OrdinalIgnoreCase)) key = key.Substring(0, key.Length - 3);
        bool small = key.EndsWith("_small", StringComparison.OrdinalIgnoreCase);
        if (small) key = key.Substring(0, key.Length - 6);
        string make = key.StartsWith("Civilian", StringComparison.OrdinalIgnoreCase) ? "CIV" : key.StartsWith("Industrial", StringComparison.OrdinalIgnoreCase) ? "IND"
            : key.StartsWith("Opa", StringComparison.OrdinalIgnoreCase) ? "OPA" : key.StartsWith("Mcrn", StringComparison.OrdinalIgnoreCase) ? "MCRN"
            : key.StartsWith("Unn", StringComparison.OrdinalIgnoreCase) ? "UNN" : "";
        int x = key.IndexOf('x');
        string size = x > 0 && x + 1 < key.Length ? key.Substring(x - 1, 3) : "";
        if (key.StartsWith("Torch", StringComparison.OrdinalIgnoreCase)) return ("", "TORCH", size, double.NaN, 1f / 3);
        if (!small && Models.TryGetValue(key, out var m)) return (make, m.Model, size, m.Fuel, m.Weight);
        return (make, small ? "SMALL DRIVE" : "DRIVE", size, double.NaN, size.StartsWith("9") ? 6 : size.StartsWith("7") ? 4 : size.StartsWith("5") ? 2 : 1);
    }

    /// <summary>A plain (not SDX2) thruster: its name without "thruster", its footprint; the burn comes from its definition.</summary>
    private static (string Make, string Model, string Size, double Fuel, float Weight) Plain(MyCubeBlock b)
    {
        var def = b.BlockDefinition;
        string name = (def?.DisplayNameText ?? b.DisplayNameText ?? "THRUSTER").ToUpperInvariant().Replace(" THRUSTER", "").Replace("THRUSTER ", "").Trim();
        if (name.Length == 0) name = "THRUSTER";
        if (name.Length > 18) name = name.Substring(0, 18);
        string size = def != null ? def.Size.X + "x" + def.Size.Y : "";
        return ("", name, size, double.NaN, 1);
    }

    private static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();

    public static Data Read(MyCubeGrid grid)
    {
        if (!ships.TryGetValue(grid.EntityId, out var d))
        {
            if (ships.Count > 16) { ships.Clear(); mainIds.Clear(); }
            ships[grid.EntityId] = d = new Data();
        }
        double now = Now;
        if (now - d.ListsAt > 5)
        {
            d.ListsAt = now;
            d.Blocks.Clear();
            try
            {
                foreach (var g in MyCubeGridGroups.Static.Mechanical.GetGroup(grid)?.Nodes.Select(n => n.NodeData) ?? new[] { grid })
                    foreach (var b in g.GetFatBlocks()) d.Blocks.Add(b);
            }
            catch (Exception e) { Plugin.Log.Throttled("drive status: block list failed: " + e.Message); }
            d.ReadAt = -100;
        }
        if (now - d.ReadAt > 1)
        {
            d.ReadAt = now;
            try { Sum(d, grid); }
            catch (Exception e) { Plugin.Log.Throttled("drive status: reading the ship failed: " + e.Message); }
        }
        return d;
    }

    private sealed class One { public IMyThrust T; public MyCubeBlock B; public string Sub; }

    private static string TypeOf(MyCubeBlock b, bool sdx)
    {
        if (sdx) return "FUSION";
        string t = (b.BlockDefinition as Sandbox.Definitions.MyThrustDefinition)?.ThrusterType.String ?? "";
        return t == "Ion" ? "ION" : t == "Atmospheric" ? "ATMO" : t == "Hydrogen" ? "H2" : t.Length > 0 ? t.ToUpperInvariant() : "THRUST";
    }

    /// <summary>Fuel a thruster burns: its gas (null for power) and L/s at full thrust (the game's own figure).</summary>
    private static (string Gas, double Rate) FuelOf(IMyThrust t)
    {
        if (!(t is MyThrust mt) || mt.FuelDefinition == null) return (null, double.NaN);
        if (mt.FuelDefinition.Id == Sandbox.Game.EntityComponents.MyResourceDistributorComponent.ElectricityId) return (null, double.NaN);
        double eff = mt.BlockDefinition?.FuelConverter?.Efficiency ?? 0, ed = mt.FuelDefinition.EnergyDensity;
        return (mt.FuelDefinition.Id.SubtypeName, eff > 0 && ed > 0 ? mt.MaxPowerConsumption / (ed * eff) : double.NaN);
    }

    private static void Sum(Data d, MyCubeGrid grid)
    {
        var drives = new List<One>();
        var thrusters = new List<One>();
        var gases = new Dictionary<string, (double Amt, double Cap)>();
        var bats = new List<Bat>();
        MyCubeBlock main = null, used = null, any = null;
        double load = 0, loadMax = 0, reac = 0, reacMax = 0, water = 0, waterCap = 0, o2 = 0, o2Cap = 0, integ = 0;
        int blocks = 0;
        d.Stored = d.StoredMax = 0;
        foreach (var b in d.Blocks)
        {
            if (b == null || b.Closed) continue;
            if (b.SlimBlock != null && b.SlimBlock.MaxIntegrity > 0) { integ += Math.Min(1, b.SlimBlock.Integrity / b.SlimBlock.MaxIntegrity); blocks++; }
            if (b is IMyShipController sc)
            {
                if (sc.IsMainCockpit) main = b;
                if (used == null && sc.IsUnderControl) used = b;
                if (any == null && sc.CanControlShip) any = b;
            }
            string sub = b.BlockDefinition?.Id.SubtypeName ?? "";
            if (b is IMyThrust thr)
            {
                var one = new One { T = thr, B = b, Sub = sub };
                if (sub.StartsWith("sdx_drive", StringComparison.OrdinalIgnoreCase)) drives.Add(one); else thrusters.Add(one);
                continue;
            }
            if (!b.IsFunctional) continue;
            if (b is IMyPowerProducer pp)
            {
                load += pp.CurrentOutput;
                if (pp.Enabled || b is SpaceEngineers.Game.ModAPI.Ingame.IMySolarPanel) loadMax += pp.MaxOutput;
                if (b is IMyReactor) { reac += pp.CurrentOutput; if (pp.Enabled) reacMax += pp.MaxOutput; }
                if (b is IMyBatteryBlock bat)
                {
                    d.Stored += bat.CurrentStoredPower;
                    d.StoredMax += bat.MaxStoredPower;
                    bats.Add(new Bat { Charge = bat.MaxStoredPower > 0 ? bat.CurrentStoredPower / bat.MaxStoredPower : 0, Flow = bat.CurrentInput - bat.CurrentOutput });
                }
            }
            if (b is IMyGasTank tank)
            {
                string gas = ShipApps.GasOf(b);
                if (gas == "Oxygen") { o2 += tank.Capacity * tank.FilledRatio; o2Cap += tank.Capacity; }
                else if (gas.Length > 0) { gases.TryGetValue(gas, out var ga); gases[gas] = (ga.Amt + tank.Capacity * tank.FilledRatio, ga.Cap + tank.Capacity); }
            }
        }
        d.Pwr = (float)Frac(load, loadMax); d.Reac = (float)Frac(reac, reacMax);
        d.O2 = (float)Frac(o2, o2Cap);
        d.Integ = blocks > 0 ? (float)(integ / blocks) : float.NaN;
        d.O2L = o2;
        var fwd = main ?? used ?? any;

        // the main drives: SDX2's fusion drives, else the thrusters pushing the way the cockpit faces (no cockpit: the
        // way the most thrust pushes)
        d.Sdx = drives.Count > 0;
        if (!d.Sdx && thrusters.Count > 0)
        {
            Vector3D way = fwd?.WorldMatrix.Forward ?? Vector3D.Zero;
            if (way == Vector3D.Zero)
            {
                double best = 0;
                var gm = grid.WorldMatrix;
                foreach (var dir in new[] { gm.Forward, gm.Backward, gm.Up, gm.Down, gm.Left, gm.Right })
                {
                    double f = thrusters.Sum(o => Vector3D.Dot(o.B.WorldMatrix.Backward, dir) > 0.98 ? o.T.MaxThrust : 0);
                    if (f > best) { best = f; way = dir; }
                }
            }
            if (way != Vector3D.Zero)
                foreach (var o in thrusters) if (Vector3D.Dot(o.B.WorldMatrix.Backward, way) > 0.98) drives.Add(o);
        }
        foreach (var o in drives) mainIds.Add(o.B.EntityId);

        // the propellant: what the main drives burn (the gas with the most thrust behind it), none when they run on power
        var byGas = new Dictionary<string, double>();
        foreach (var o in drives) { string k = FuelOf(o.T).Gas ?? ""; byGas.TryGetValue(k, out double a); byGas[k] = a + o.T.MaxThrust; }
        string prop = byGas.Count == 0 ? (d.Sdx || gases.ContainsKey("Water") ? "Water" : gases.ContainsKey("Hydrogen") ? "Hydrogen" : null)
            : byGas.OrderByDescending(kv => kv.Value).First().Key;
        if (d.Sdx) prop = "Water";
        d.PropGas = string.IsNullOrEmpty(prop) ? null : prop;
        d.Prop = d.PropGas == null ? "BAT" : GasLabel(d.PropGas);
        if (d.PropGas != null)
        {
            gases.TryGetValue(d.PropGas, out var pg);
            water = pg.Amt; waterCap = pg.Cap;
            d.Water = (float)Frac(water, waterCap);
            d.HasWater = water > 0;
        }
        else
        {
            // electric drives: the feed is the power, the batteries stand in for the tanks (WaterL stays 0: no litres)
            water = 0;
            d.Water = d.StoredMax > 0 ? d.Stored / d.StoredMax : float.NaN;
            d.HasWater = loadMax > 0;
        }
        d.WaterL = water;

        // drives: one panel each, or one per model when there are more than four
        drives.Sort((a, b) => string.CompareOrdinal(a.Sub, b.Sub) != 0 ? string.CompareOrdinal(a.Sub, b.Sub) : a.B.EntityId.CompareTo(b.B.EntityId));
        d.Drives.Clear();
        d.DriveCount = drives.Count; d.DrivesLit = 0; d.DrivesDamaged = d.DrivesOffAxis = d.DrivesOn = 0; d.Force = d.Max = d.Burn = d.Draw = d.BurnMax = d.DrawMax = 0;
        bool group = drives.Count > 4;
        Drive cur = null;
        for (int i = 0; i < drives.Count; i++)
        {
            var o = drives[i];
            if (cur == null || !group || drives[i - 1].Sub != o.Sub)
            {
                var m = d.Sdx ? Model(o.Sub) : Plain(o.B);
                cur = new Drive { Make = m.Make, Model = m.Model, Size = m.Size, Weight = 0, Burn = 0, First = i + 1, Id = o.B.EntityId, Type = TypeOf(o.B, d.Sdx) };
                d.Drives.Add(cur);
            }
            var mm = d.Sdx ? Model(o.Sub) : Plain(o.B);
            var fuel = FuelOf(o.T);
            if (double.IsNaN(mm.Fuel)) mm.Fuel = fuel.Rate;
            if (fuel.Gas == null && !d.Sdx) cur.Electric = true;
            cur.Count++; cur.Last = i + 1;
            cur.Weight += mm.Weight;
            bool working = o.T.IsWorking;
            if (working) { cur.Lit++; d.DrivesLit++; }
            if (o.B.IsFunctional && o.T.Enabled) { cur.On++; d.DrivesOn++; }
            var slim = o.B.SlimBlock;
            float integ1 = slim != null && slim.MaxIntegrity > 0 ? slim.Integrity / slim.MaxIntegrity : 1;
            cur.Integ = Math.Min(cur.Integ, integ1);
            if (integ1 < 0.999f) d.DrivesDamaged++;
            double now = o.T.CurrentThrust;
            cur.Force += now; cur.Max += working ? o.T.MaxEffectiveThrust : 0;
            double use = o.T.MaxThrust > 0 ? now / o.T.MaxThrust : 0;
            if (cur.Electric) { cur.Burn = double.NaN; if (o.T is MyThrust et) { cur.Draw += et.MaxPowerConsumption * use; d.DrawMax += et.MaxPowerConsumption; } }
            else { cur.Burn += mm.Fuel * use; if (!double.IsNaN(mm.Fuel)) d.BurnMax += mm.Fuel; }
            // SDX2's rule: every fusion drive faces the core's forward (plain main drives are picked that way already)
            if (d.Sdx && fwd != null && Vector3D.Dot(o.B.WorldMatrix.Backward, fwd.WorldMatrix.Forward) < 0.98) { cur.Aligned = false; d.DrivesOffAxis++; }
        }
        foreach (var dr in d.Drives)
        {
            dr.Thr = F(Frac(dr.Force, dr.Max));
            dr.Title = dr.Count == 1 ? "DRIVE " + dr.First.ToString("00") : "DRIVES " + dr.First.ToString("00") + "-" + dr.Last.ToString("00");
            d.Force += dr.Force; d.Max += dr.Max;
            d.Burn += double.IsNaN(dr.Burn) ? 0 : dr.Burn;
            d.Draw += dr.Draw;
        }
        if (d.Drives.Count > 4)        // more than four models: keep the four biggest
        {
            var keep = d.Drives.OrderByDescending(x => x.Weight).Take(4).ToList();
            d.Drives.RemoveAll(x => !keep.Contains(x));
        }
        d.Thr = F(Frac(d.Force, d.Max));

        // batteries: up to seven rows, shared out between them
        d.Bats.Clear();
        int rows = Math.Min(7, bats.Count);
        d.FlowMax = 0;
        for (int i = 0; i < rows; i++)
        {
            int a = i * bats.Count / rows, z = (i + 1) * bats.Count / rows;
            float c = 0, f = 0;
            for (int k = a; k < z; k++) { c += bats[k].Charge; f += bats[k].Flow; }
            var row = new Bat { Name = z - a == 1 ? "B" + (a + 1).ToString("00") : "B" + (a + 1).ToString("00") + "-" + z.ToString("00"), Charge = c / Math.Max(1, z - a), Flow = f };
            d.FlowMax = Math.Max(d.FlowMax, Math.Abs(f));
            d.Bats.Add(row);
        }
        try { d.Mass = fwd is IMyShipController s2 ? s2.CalculateShipMass().PhysicalMass : grid.Physics?.Mass ?? 0; } catch { d.Mass = grid.Physics?.Mass ?? 0; }
    }

    // ------------------------------------------------------------------ drawing

    private static readonly Color Bg = new Color(6, 12, 10), G = new Color(110, 255, 150), GM = new Color(60, 170, 95), GD = new Color(25, 70, 42);
    private static readonly Color Warn = new Color(255, 170, 80), Bad = new Color(255, 100, 80);

    /// <summary>Draws in design units (a fixed layout) scaled into the screen, and clips what falls below its bottom.</summary>
    internal struct Pen
    {
        public IPaint P; public float X, Y, K, MaxY;
        private bool Out(float y) => y > MaxY;
        public void Rect(float x, float y, float w, float h, Color c)
        {
            if (Out(y)) return;
            h = Math.Min(h, MaxY - y);
            P.Rect(X + x * K, Y + y * K, w * K, h * K, c);
        }
        public void Box(float x0, float y0, float x1, float y1, float w, Color c)
        {
            float t = Math.Max(1, w * K) / K;
            Rect(x0, y0, x1 - x0, t, c); Rect(x0, y1 - t, x1 - x0, t, c); Rect(x0, y0, t, y1 - y0, c); Rect(x1 - t, y0, t, y1 - y0, c);
        }
        public void Line(float x1, float y1, float x2, float y2, float w, Color c)
        {
            if (Out(y1) || Out(y2)) return;
            P.Line(X + x1 * K, Y + y1 * K, X + x2 * K, Y + y2 * K, Math.Max(1, w * K), c);
        }
        public void Dot(float x, float y, float r, Color c) { if (!Out(y + r)) P.Dot(X + x * K, Y + y * K, Math.Max(0.7f, r * K), c); }
        /// <summary>A circle outline w thick (two dots, the inner one in the background colour).</summary>
        public void Ring(float x, float y, float r, float w, Color c, Color inside) { Dot(x, y, r + w / 2, c); Dot(x, y, Math.Max(0, r - w / 2), inside); }
        /// <summary>An arc from a0 to a1 degrees (0 = right, clockwise), w thick.</summary>
        public void Arc(float x, float y, float r, float a0, float a1, float w, Color c, float step = 8)
        {
            if (a1 <= a0) return;
            int n = Math.Max(1, (int)Math.Ceiling((a1 - a0) / step));
            float da = (a1 - a0) / n, over = 0.6f;
            for (int i = 0; i < n; i++)
            {
                double u = MathHelper.ToRadians(a0 + i * da - over), v = MathHelper.ToRadians(a0 + (i + 1) * da + over);
                Line(x + r * (float)Math.Cos(u), y + r * (float)Math.Sin(u), x + r * (float)Math.Cos(v), y + r * (float)Math.Sin(v), w, c);
            }
        }
        public void Text(string s, float x, float y, float px, Color c, Align a = Align.Left, bool mono = true)
        {
            if (Out(y + px * 0.8f)) return;
            P.Text(s, X + x * K, Y + y * K, px * K, c, a, mono);
        }
    }

    private static string Pct(float v) => float.IsNaN(v) ? "--" : ((int)Math.Round(v * 100)).ToString() + "%";

    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        // three layouts: tall (as the screen in the show), squarish (no batteries) and wide
        float dw, dh; int kind;
        if (W < H * 0.8f) { dw = 640; dh = 1000; kind = 0; }
        else if (W < H * 1.45f) { dw = 660; dh = 760; kind = 1; }
        else { dw = 1280; dh = 720; kind = 2; }
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };

        float rx0 = kind == 2 ? 140 : kind == 1 ? 100 : 92, rdx = kind == 2 ? 200 : 92;
        Rings(pen, d, rx0, rdx);
        float px0 = kind == 1 ? 25 : 30;
        for (int i = 0; i < 4; i++)
        {
            float x = kind == 2 ? 30 + i * 310 : px0 + (i % 2) * 310;
            float y = kind == 2 ? 108 : 108 + (i / 2) * 278;
            // only the drives the ship has (the first card stays, saying there's none)
            if (i > 0 && i >= d.Drives.Count) continue;
            Panel(pen, i < d.Drives.Count ? d.Drives[i] : null, i, x, y, d, t);
        }
        if (kind == 0)
        {
            Hatch(pen, 30, 610, 644);
            Batteries(pen, d, 30, 662);
            Core(pen, d, 30, 840, 580, 160);
        }
        else if (kind == 1) Core(pen, d, 25, 650, 610, 110);
        else
        {
            Hatch(pen, 30, 1250, 352);
            Batteries(pen, d, 30, 366);
            Core(pen, d, 650, 366, 600, 354);
        }
    }

    private static void Rings(Pen pen, Data d, float x0, float dx)
    {
        // the propellant ring: the drives' fuel, or the batteries for electric drives
        var rings = new (string Name, float V)[] { ("PWR", d.Pwr), ("REAC", d.Reac), (d.Prop, d.Water), ("O2", d.O2), ("THR", d.Thr), ("INTG", d.Integ) };
        for (int i = 0; i < rings.Length; i++)
        {
            float cx = x0 + i * dx, cy = 46;
            var (name, v) = rings[i];
            pen.Arc(cx, cy, 26, 0, 360, 1, GD, 12);
            if (!float.IsNaN(v)) pen.Arc(cx, cy, 26, -90, -90 + 360 * MathHelper.Clamp(v, 0, 1), 5, v < 0.2f && name != "THR" && name != "PWR" ? Warn : G, 10);
            pen.Arc(cx, cy, 18, 200 + i * 40, 320 + i * 40, 3, GM, 12);
            pen.Arc(cx, cy, 12, 20 + i * 70, 140 + i * 70, 2, GM, 15);
            pen.Dot(cx, cy, 3, G);
            pen.Text(name + " " + Pct(v), cx, cy + 34, 8, GM, Align.Center);
        }
    }

    private static void Hatch(Pen pen, float x0, float x1, float y)
    {
        for (float k = x0; k < x1; k += 6) pen.Line(k, y, k + 3, y + 6, 1, GM);
    }

    private static void Cell(Pen pen, float x, float y, float w, string s, Color c, bool fill)
    {
        if (fill) pen.Rect(x, y, w, 10, c); else pen.Box(x, y, x + w, y + 10, 1, c);
        pen.Text(s, x + 3, y + 1, 8, fill ? Bg : c);
    }

    private static void Panel(Pen pen, Drive dr, int i, float x, float y, Data d, double t)
    {
        const float pw = 290;
        bool on = dr != null && dr.Lit > 0;
        bool hurt = dr != null && dr.Integ < 0.999f;
        Color lit = on ? G : GD;
        string state = dr == null ? "NO DRIVE" : dr.Lit == 0 ? (dr.On == 0 ? "OFF" : "COLD") : hurt ? "DAMAGED" : dr.Lit < dr.Count ? dr.Lit + "/" + dr.Count + " LIT" : "OPTIMAL";
        string model = dr == null ? "" : (dr.Make.Length > 0 ? dr.Make + " " : "") + dr.Model + (dr.Count > 1 ? " x" + dr.Count : "") + "  ";
        string title = dr?.Title ?? "DRIVE " + (i + 1).ToString("00");
        float room = pw - 12 - (model + state).Length * 9 * 0.6f;
        float tpx = Math.Max(9, Math.Min(18, room / (Math.Max(1, title.Length) * 0.62f)));
        int fit = Math.Max(3, (int)(room / (tpx * 0.62f)));
        if (title.Length > fit) title = title.Substring(0, fit - 1) + ".";
        pen.Text(title, x + 2, y + (18 - tpx) / 2, tpx, dr != null ? G : GD, Align.Left, false);
        pen.Text(model + state, x + pw - 4, y + 6, 9, dr == null ? GD : hurt ? Warn : on ? G : GM, Align.Right, false);
        // dotted frame: top and right
        for (float k = 0; k < pw; k += 8) pen.Dot(x + k, y + 24, 0.7f, GM);
        for (float k = 24; k < 222; k += 8) pen.Dot(x + pw, y + k, 0.7f, GM);
        pen.Dot(x, y + 24, 1.8f, G);
        Schematic(pen, dr, x + 6, y + 34, 122, t);

        // the readouts, two columns
        var rows = new (string K, string V, Color C)[]
        {
            ("THR", dr == null ? "--" : Pct(dr.Thr), lit),
            ("FRC", dr == null ? "--" : (dr.Force / 1e6).ToString(dr.Force < 1e8 ? "0.0" : "0", C) + " MN", lit),
            dr != null && dr.Electric ? ("DRAW", ReactorApp.Power((float)dr.Draw), lit) : ("BURN", dr == null || double.IsNaN(dr.Burn) ? "--" : dr.Burn.ToString("0.0", C) + " L/s", lit),
            ("MAX", dr == null ? "--" : (dr.Max / 1e6).ToString(dr.Max < 1e8 ? "0.0" : "0", C) + " MN", lit),
            ("INTG", dr == null ? "--" : Pct(dr.Integ), hurt ? Warn : lit),
            d.Sdx ? ("SIG", dr == null ? "--" : ((int)(98 * Math.Sqrt(dr.Weight * dr.Thr))).ToString() + " km", lit) : ("TYPE", dr == null ? "--" : dr.Type, lit),
        };
        for (int r = 0; r < rows.Length; r++)
        {
            float cy = y + 38 + r * 18;
            bool fill = on || (rows[r].C == Warn);
            Cell(pen, x + 144, cy, 60, rows[r].K, rows[r].C, fill);
            Cell(pen, x + 212, cy, 70, rows[r].V, rows[r].C, fill);
        }

        // the log
        if (dr != null)
        {
            bool feed = d.HasWater;
            string[] log =
            {
                "///",
                "<DRIVE MASTER LOAD CONTROL>",
                dr.Electric ? "POWER FEED " + (feed ? "<OK>" : "<NONE>") + " // " + ReactorApp.Power((float)dr.Draw)
                    : "FUEL FEED " + (feed ? "<OK>" : "<DRY>") + " // " + d.Prop + " " + (double.IsNaN(dr.Burn) ? "--" : dr.Burn.ToString("0.0", C)),
                "// AXIS " + (dr.Aligned ? "FWD <OK>" : "OFF <!!>"),
                "DRV " + dr.First.ToString("00") + "  " + (on ? "IGNITED <OK> ARMED" : dr.On > 0 ? "READY <--> COLD" : "SAFED <--> OFF") + " - 00///",
            };
            for (int r = 0; r < log.Length; r++)
                pen.Text(log[r], x + 6, y + 164 + r * 10, 8, (r == 2 && !feed) || (r == 3 && !dr.Aligned) ? Warn : GM);
        }

        // footer fields
        float fy = y + 216;
        string id = dr == null ? "-------" : (Math.Abs(dr.Id) % 10000000).ToString("0000000");
        var fields = new (float X, float W, string S)[] { (0, 88, id), (90, 72, dr == null ? "---" : (dr.Size.Length > 0 ? dr.Size : dr.Type)), (164, 88, dr == null ? "------" : d.Sdx ? "W " + dr.Weight.ToString("0.#", C) : dr.Type) };
        foreach (var f in fields)
        {
            pen.Box(x + 6 + f.X, fy, x + 6 + f.X + f.W, fy + 16, 1, dr != null ? GM : GD);
            pen.Text(f.S, x + 10 + f.X, fy + 4, 8, dr != null ? G : GD);
        }
        pen.Box(x + pw - 22, fy, x + pw - 4, fy + 16, 1, dr != null ? GM : GD);
        if (on) pen.Rect(x + pw - 15, fy + 6, 4, 4, G);
    }

    private static float Hash(long id, int i)
    {
        uint v = (uint)(id ^ (id >> 32)) * 2654435761u + (uint)i * 40503u;
        v ^= v >> 13; v *= 0x5bd1e995; v ^= v >> 15;
        return (v & 0xFFFFFF) / (float)0x1000000;
    }

    /// <summary>Nested squares with corner brackets and a cluster of injector nodes; the lit ones ring and pulse with thrust.</summary>
    private static void Schematic(Pen pen, Drive dr, float x0, float y0, float sz, double t)
    {
        bool on = dr != null && dr.Lit > 0;
        pen.Box(x0, y0, x0 + sz, y0 + sz, 1.5f, dr != null ? G : GD);
        pen.Box(x0 + 6, y0 + 6, x0 + sz - 6, y0 + sz - 6, 1, GM);
        pen.Box(x0 + 14, y0 + 14, x0 + sz - 14, y0 + sz - 14, 1, GD);
        for (int k = 0; k < 4; k++)
        {
            float cx = x0 + (k % 2 == 0 ? 3 : sz - 3), cy = y0 + (k < 2 ? 3 : sz - 3);
            float dx = k % 2 == 0 ? 8 : -8, dy = k < 2 ? 8 : -8;
            pen.Line(cx, cy, cx + dx, cy, 1.5f, G); pen.Line(cx, cy, cx, cy + dy, 1.5f, G);
        }
        if (dr == null) { pen.Text("NO DRIVE", x0 + sz / 2, y0 + sz / 2 - 5, 10, GD, Align.Center, false); return; }
        var pts = new Vector2[9];
        for (int j = 0; j < pts.Length; j++) pts[j] = new Vector2(x0 + sz * (0.3f + 0.4f * Hash(dr.Id, j * 2)), y0 + sz * (0.25f + 0.5f * Hash(dr.Id, j * 2 + 1)));
        for (int j = 1; j < pts.Length; j++) pen.Line(pts[j - 1].X, pts[j - 1].Y, pts[j].X, pts[j].Y, 1, GM);
        int hot = on ? 1 + (int)Math.Round(dr.Thr * 3) : 0;
        for (int j = 0; j < pts.Length; j++)
        {
            bool h = j % 3 == 2 && j / 3 < hot || (on && j == 4);
            if (h)
            {
                float r = 4.5f + 1.5f * (float)Math.Sin(t * (3 + 6 * dr.Thr) + j) * dr.Thr;
                pen.Ring(pts[j].X, pts[j].Y, r, 1.3f, G, Bg);
            }
            pen.Dot(pts[j].X, pts[j].Y, 1.6f, on ? G : GM);
        }
        if (!on) pen.Text(dr.On > 0 ? "COLD" : "OFFLINE", x0 + sz / 2, y0 + sz / 2 - 6, 11, G, Align.Center, false);
    }

    private static void Batteries(Pen pen, Data d, float x0, float y0)
    {
        for (int side = 0; side < 2; side++)
        {
            float x = x0 + side * 310;
            Cell(pen, x, y0, 92, side == 0 ? "BATTERY CHARGE" : "BATTERY FLOW", G, true);
            float flow = d.Bats.Sum(b => b.Flow);
            Cell(pen, x + 192, y0, 98, side == 0 ? Energy(d.Stored) : (flow >= 0 ? "+" : "") + ReactorApp.Power(flow), flow < 0 && side == 1 ? Warn : G, true);
            pen.Line(x, y0 + 16, x + 290, y0 + 16, 1, GD);
            if (d.Bats.Count == 0 && side == 0) pen.Text("NO BATTERIES", x + 145, y0 + 70, 10, GM, Align.Center, false);
            for (int r = 0; r < d.Bats.Count; r++)
            {
                var b = d.Bats[r];
                float ry = y0 + 30 + r * 19;
                pen.Line(x, ry + 5, x + 290, ry + 5, 1, GD);
                pen.Text(b.Name, x, ry, 8, GM);
                if (side == 0)
                {
                    var c = b.Charge < 0.2f ? Bad : G;
                    if (b.Charge > 0.01f) pen.Line(x + 34, ry + 5, x + 34 + 60 * b.Charge, ry + 5, 2.5f, c);
                    int n = (int)Math.Round(b.Charge * 8);
                    for (int k = 0; k < 8; k++)
                    {
                        float cx = x + 124 + k * 17;
                        if (k < n) pen.Dot(cx, ry + 5, 3.2f, c); else pen.Ring(cx, ry + 5, 2, 1, GD, Bg);
                    }
                    pen.Ring(x + 285, ry + 5, 5, 1.5f, b.Charge >= 0.999f ? G : GM, GD);
                }
                else
                {
                    float io = d.FlowMax > 0 ? MathHelper.Clamp(b.Flow / d.FlowMax, -1, 1) : 0;
                    float cx = x + 150 + io * 100;
                    var c = io >= 0 ? G : Warn;
                    pen.Line(x + 150, ry + 5, cx, ry + 5, 2, c);
                    pen.Ring(cx, ry + 5, 4 + Math.Abs(io) * 4, 1.3f, c, Bg);
                    pen.Dot(x + 150, ry + 5, 1.5f, GM);
                    pen.Text((b.Flow >= 0 ? "+" : "") + b.Flow.ToString("0.00", C) + " MW", x + 290, ry, 8, GM, Align.Right);
                }
            }
        }
    }

    private static string Energy(float mwh) => mwh >= 1 ? mwh.ToString(mwh < 100 ? "0.0" : "0", C) + " MWh" : (mwh * 1000).ToString("0", C) + " kWh";

    private static void Core(Pen pen, Data d, float x0, float y0, float w, float h)
    {
        double g = d.Mass > 0 ? d.Force / d.Mass / 9.81 : 0;
        string summary = (d.DriveCount == 0 ? "NO DRIVES" : d.DrivesLit == d.DriveCount ? "NOMINAL" : d.DrivesLit == 0 ? "COLD" : "DEGRADED")
            + "  //  " + d.DrivesLit + " OF " + d.DriveCount + " LIT  //  " + g.ToString("0.00", C) + " G  //  "
            + (d.Electric ? "DRAW " + ReactorApp.Power((float)d.Draw) : d.Prop + " " + d.Burn.ToString("0.0", C) + " L/s");
        Color sc = d.DriveCount > 0 && d.DrivesLit < d.DriveCount && d.DrivesLit > 0 ? Warn : GM;
        if (h < 140)
        {
            // squarish screens: a strip with the summary and one long segmented bar
            pen.Text("DRIVE CORE STATUS", x0, y0 + 4, 20, G, Align.Left, false);
            pen.Text(summary, x0, y0 + 32, 9, sc, Align.Left, false);
            float bx = x0, by = y0 + 56, bw = w, segs = 40, sw = bw / segs;
            pen.Box(bx, by, bx + bw, by + 22, 1, GD);
            for (int s = 0; s < (int)Math.Round(d.Thr * segs); s++) pen.Rect(bx + 3 + s * sw, by + 4, sw - 3, 14, G);
            pen.Text("THRUST " + Pct(d.Thr), x0 + w, y0 + 84, 9, GM, Align.Right);
            return;
        }
        pen.Line(x0 + 12, y0, x0 + 12, y0 + h + 40, 1.5f, GM);
        foreach (var yy in new[] { y0 + 6, y0 + h - 40 })
        {
            pen.Ring(x0 + 12, yy, 8, 1.5f, G, Bg);
            pen.Dot(x0 + 12, yy, 3, G);
        }
        float tx = x0 + w * 0.52f;
        pen.Text("DRIVE CORE STATUS", tx, y0 + 2, 20, G, Align.Center, false);
        pen.Text(summary, tx, y0 + 28, 9, sc, Align.Center, false);

        // the thrust gauge: the upper arc of a big dial, cut off by the bottom of the screen
        float r = Math.Min(w * 0.28f, h * 0.81f), gx = x0 + 170, gy = y0 + 70 + r;
        for (int a = 200; a <= 340; a += 4)
        {
            float r0 = r + (a % 20 == 0 ? 6 : 2);
            float ca = (float)Math.Cos(MathHelper.ToRadians(a)), sa = (float)Math.Sin(MathHelper.ToRadians(a));
            pen.Line(gx + r * ca, gy + r * sa, gx + r0 * ca, gy + r0 * sa, 1, GM);
        }
        pen.Arc(gx, gy, r - 22, 200, 340, 2, GD, 6);
        pen.Arc(gx, gy, r - 10, 200, 200 + 140 * d.Thr, 8, G, 5);
        for (int k = 0; k < 5; k++)
        {
            double a = MathHelper.ToRadians(200 + k * 35);
            pen.Text((k * 25).ToString(), gx + (r + 16) * (float)Math.Cos(a), gy + (r + 16) * (float)Math.Sin(a) - 4, 8, GM, Align.Center);
        }
        pen.Text(Pct(d.Thr), gx + 10, gy - r * 0.54f, 20, G, Align.Center, false);
        pen.Text("CORE OUTPUT", gx + 10, gy - r * 0.54f + 24, 9, GM, Align.Center, false);

        // a bar per drive panel, for the drives the ship has (one at least)
        int bars = Math.Max(1, Math.Min(4, d.Drives.Count));
        float bx0 = x0 + w - bars * 52 + 2, top = y0 + 50, bot = Math.Min(y0 + h - 20, gy);
        for (int k = 0; k < bars; k++)
        {
            var dr = k < d.Drives.Count ? d.Drives[k] : null;
            float bx = bx0 + k * 52;
            pen.Box(bx, top, bx + 36, bot, 1, GD);
            int n = (int)((bot - top - 8) / 7), lit = dr == null ? 0 : (int)Math.Round(dr.Thr * n);
            for (int s = 0; s < lit; s++)
            {
                float sy = bot - 8 - s * 7;
                pen.Rect(bx + 4, sy, 28, 4, dr.Integ < 0.999f ? Warn : G);
            }
            pen.Text(dr == null ? "--" : "D" + dr.First.ToString("00"), bx + 18, bot + 4, 8, GM, Align.Center);
        }
    }
}
