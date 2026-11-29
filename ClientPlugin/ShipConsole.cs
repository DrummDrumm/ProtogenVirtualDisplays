using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Cube;
using Sandbox.ModAPI.Ingame;
using VRageMath;
using IMyCargoContainer = Sandbox.ModAPI.Ingame.IMyCargoContainer;
using IMyLandingGear = SpaceEngineers.Game.ModAPI.Ingame.IMyLandingGear;
using static ProtogenVirtualDisplays.ReactorApp;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The ship console and the approach tunnel, after the screens in The Expanse's cockpits. The console has the tanks,
/// a systems list, RCS triangles (thrust each way and turning), a burn plan to stop (or the power history) and the
/// battery cells. The tunnel shows the flight path as frames flying past, at the ship's speed, toward where it's going.
/// They're read from the grid the screen is on, and anything on it by rotors and pistons, with the seat or the grid's
/// main cockpit as forward.
/// </summary>
internal static class ShipConsole
{
    // ------------------------------------------------------------------ reading the ship

    internal sealed class Tank { public string Name; public float Fill; public bool Water, Oxygen; }

    internal sealed class Sys { public string Name; public int Count, On, Ok; }

    internal sealed class Data
    {
        public long Grid;
        public double ListsAt = -100, ReadAt = -100, SampleAt = -100;
        public readonly List<MyCubeBlock> Blocks = new List<MyCubeBlock>();
        public string Name = "";
        public readonly List<Tank> Tanks = new List<Tank>();
        public float Water = float.NaN, Cargo = float.NaN;
        /// <summary>The propellant's name for the tank panel (WATER, HYDROGEN...).</summary>
        public string PropName = "WATER";
        public readonly Sys[] Systems =
        {
            new Sys { Name = "DRIVES" }, new Sys { Name = "RCS" }, new Sys { Name = "REACTORS" }, new Sys { Name = "BATTERIES" },
            new Sys { Name = "ANTENNAS" }, new Sys { Name = "GYROS" }, new Sys { Name = "CONNECTORS" }, new Sys { Name = "DAMPENERS" },
        };
        /// <summary>Thrust in use each way, 0-1 of what can push that way: forward, up, left, back, down, right.</summary>
        public readonly float[] Thrust = new float[6];
        /// <summary>N: the most thrust each way, the same order.</summary>
        public readonly double[] ThrustMax = new double[6];
        public float BatStored, BatMax, BatIn, BatOut;
        public readonly List<float> Cells = new List<float>();
        public int Batteries;
        public float Load, LoadMax;
        /// <summary>The power load and what can be made, MW, a sample every 2 s, oldest first (2 minutes).</summary>
        public readonly List<(float Load, float Max)> History = new List<(float, float)>();
        public double Mass;
        public bool Dampeners, Docked, DockReady, Gear;
        /// <summary>The tunnel's frames: how far they've flown (in frame spacings) and when that was worked out.</summary>
        public double Phase, PhaseAt = -1;
    }

    private static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();

    /// <summary>The seat, or the grid's controller to take forward from: the main cockpit, one in use, any; else the screen's block.</summary>
    public static MyCubeBlock Forward(Data d, MyCubeBlock screen)
    {
        MyCubeBlock any = null, used = null;
        foreach (var b in d.Blocks)
        {
            if (!(b is IMyShipController sc) || b.Closed) continue;
            if (sc.IsMainCockpit) return b;
            if (used == null && sc.IsUnderControl) used = b;
            if (any == null && sc.CanControlShip) any = b;
        }
        return used ?? any ?? screen;
    }

    public static Data Read(MyCubeGrid grid, MyCubeBlock seat)
    {
        if (!ships.TryGetValue(grid.EntityId, out var d))
        {
            if (ships.Count > 16) ships.Clear();
            ships[grid.EntityId] = d = new Data { Grid = grid.EntityId };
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
            catch (Exception e) { Plugin.Log.Throttled("ship console: block list failed: " + e.Message); }
            d.ReadAt = -100;
        }
        if (now - d.ReadAt > 1)
        {
            d.ReadAt = now;
            try { Sum(d, grid, seat is IMyShipController ? seat : Forward(d, seat)); }
            catch (Exception e) { Plugin.Log.Throttled("ship console: reading the ship failed: " + e.Message); }
        }
        return d;
    }

    private static void Sum(Data d, MyCubeGrid grid, MyCubeBlock fwd)
    {
        d.Name = grid.DisplayName ?? "";
        d.Tanks.Clear(); d.Cells.Clear();
        foreach (var s in d.Systems) s.Count = s.On = s.Ok = 0;
        Array.Clear(d.Thrust, 0, 6); Array.Clear(d.ThrustMax, 0, 6);
        var use = new double[6];
        d.BatStored = d.BatMax = d.BatIn = d.BatOut = d.Load = d.LoadMax = 0;
        d.Batteries = 0;
        d.Docked = d.DockReady = d.Gear = false;
        double water = 0, waterCap = 0, cargo = 0, cargoMax = 0;
        var m = fwd?.WorldMatrix ?? grid.WorldMatrix;
        var dirs = new[] { m.Forward, m.Up, m.Left, m.Backward, m.Down, m.Right };
        // the main drives and their propellant (water on SDX2, hydrogen for hydrogen thrusters; electric drives: water tanks)
        var ds = DriveStatus.Read(grid);
        string prop = ds.PropGas ?? "Water";
        d.PropName = prop.ToUpperInvariant();
        var cells = new List<float>();

        foreach (var b in d.Blocks)
        {
            if (b == null || b.Closed) continue;
            bool ok = b.IsFunctional && (b.SlimBlock == null || b.SlimBlock.Integrity >= b.SlimBlock.MaxIntegrity - 0.01f);
            bool on = b.IsFunctional && (!(b is IMyFunctionalBlock fb) || fb.Enabled);
            string sub = b.BlockDefinition?.Id.SubtypeName ?? "";
            int sys = -1;
            switch (b)
            {
                case IMyThrust thr:
                    sys = DriveStatus.IsDrive(b) ? 0 : 1;
                    if (thr.IsWorking)
                    {
                        Vector3D push = thr.WorldMatrix.Backward;     // a thruster pushes away from its flame
                        double max = thr.MaxEffectiveThrust, cur = thr.CurrentThrust;
                        for (int i = 0; i < 6; i++)
                        {
                            double k = Math.Max(0, Vector3D.Dot(push, dirs[i]));
                            d.ThrustMax[i] += max * k; use[i] += cur * k;
                        }
                    }
                    break;
                case IMyReactor _: sys = 2; break;
                case IMyBatteryBlock bat:
                    sys = 3;
                    if (b.IsFunctional)
                    {
                        d.Batteries++;
                        d.BatStored += bat.CurrentStoredPower; d.BatMax += bat.MaxStoredPower;
                        d.BatIn += bat.CurrentInput; d.BatOut += bat.CurrentOutput;
                        cells.Add(bat.MaxStoredPower > 0 ? bat.CurrentStoredPower / bat.MaxStoredPower : 0);
                    }
                    break;
                case IMyRadioAntenna _: case IMyLaserAntenna _: case IMyBeacon _: sys = 4; break;
                case IMyGyro _: sys = 5; break;
                case IMyShipConnector con:
                    sys = 6;
                    if (con.Status == MyShipConnectorStatus.Connected) d.Docked = true;
                    else if (con.Status == MyShipConnectorStatus.Connectable) d.DockReady = true;
                    break;
                case IMyLandingGear lg: if (lg.IsLocked) d.Gear = true; break;
            }
            if (sys >= 0) { var s = d.Systems[sys]; s.Count++; if (on) s.On++; if (ok) s.Ok++; }
            if (!b.IsFunctional) continue;

            if (b is IMyPowerProducer pp)
            {
                d.Load += pp.CurrentOutput;
                if (pp.Enabled || b is SpaceEngineers.Game.ModAPI.Ingame.IMySolarPanel) d.LoadMax += pp.MaxOutput;
            }
            if (b is IMyGasTank tank)
            {
                string gas = ShipApps.GasOf(b);
                bool w = gas == prop, o = gas == "Oxygen";
                if (w) { water += tank.Capacity * tank.FilledRatio; waterCap += tank.Capacity; }
                d.Tanks.Add(new Tank { Name = gas.Length > 0 ? DriveStatus.GasLabel(gas) : "GAS", Fill = (float)tank.FilledRatio, Water = w, Oxygen = o });
            }
            if (b is IMyCargoContainer && b.HasInventory && b.GetInventory(0) is Sandbox.Game.MyInventory inv)
            {
                cargo += (double)inv.CurrentVolume; cargoMax += (double)inv.MaxVolume;
            }
        }
        for (int i = 0; i < 6; i++) d.Thrust[i] = F(Frac(use[i], d.ThrustMax[i]));

        // tanks: one column each, or one a kind (water, oxygen, the rest) when there are more than five
        d.Tanks.Sort((a, b) => (a.Water ? 0 : a.Oxygen ? 1 : 2).CompareTo(b.Water ? 0 : b.Oxygen ? 1 : 2));
        if (d.Tanks.Count > 5)
        {
            var groups = d.Tanks.GroupBy(t => t.Name).Select(g => new Tank { Name = g.Key + " x" + g.Count(), Fill = g.Average(t => t.Fill), Water = g.First().Water, Oxygen = g.First().Oxygen }).ToList();
            d.Tanks.Clear(); d.Tanks.AddRange(groups.Take(5));
        }
        else
        {
            var seen = new Dictionary<string, int>();
            foreach (var t in d.Tanks) { seen.TryGetValue(t.Name, out int n); seen[t.Name] = ++n; t.Name += "-" + n; }
        }
        d.Water = waterCap > 0 ? (float)(water / waterCap) : float.NaN;
        d.Cargo = cargoMax > 0 ? (float)(cargo / cargoMax) : float.NaN;

        // battery cells: up to ten bars, batteries shared out between them
        int bars = Math.Min(10, cells.Count);
        for (int i = 0; i < bars; i++)
        {
            int a = i * cells.Count / bars, z = (i + 1) * cells.Count / bars;
            float sum = 0; for (int k = a; k < z; k++) sum += cells[k];
            d.Cells.Add(sum / Math.Max(1, z - a));
        }

        var sc = fwd as IMyShipController;
        d.Dampeners = sc?.DampenersOverride ?? false;
        var damp = d.Systems[7];
        damp.Count = sc != null ? 1 : 0; damp.On = d.Dampeners ? 1 : 0; damp.Ok = sc != null && fwd.IsFunctional ? 1 : 0;
        try { d.Mass = sc != null ? sc.CalculateShipMass().PhysicalMass : grid.Physics?.Mass ?? 0; } catch { d.Mass = grid.Physics?.Mass ?? 0; }

        if (Now - d.SampleAt >= 2)
        {
            d.SampleAt = Now;
            d.History.Add((d.Load, d.LoadMax));
            if (d.History.Count > 60) d.History.RemoveAt(0);
        }
    }

    // ------------------------------------------------------------------ the console

    private static readonly Color Bg = new Color(12, 9, 10), Cream = new Color(232, 222, 200), Dim = new Color(110, 100, 88);
    private static readonly Color Orange = new Color(246, 146, 48), Amber = new Color(242, 196, 70), Cyan = new Color(40, 205, 225);
    private static readonly Color RedLine = new Color(205, 70, 52), GreenLamp = new Color(120, 230, 140), Off = new Color(44, 34, 26);

    /// <summary>Draws the console into W x H; history = the power graph in place of the burn plan.</summary>
    public static void Draw(IPaint p, Data d, MyCubeBlock fwd, float x0, float y0, float W, float H, double t, bool history)
    {
        p.Rect(x0, y0, W, H, Bg);
        float u = Math.Min(W, H), e = Math.Max(1, u / 300);
        float m = Math.Max(3, u * 0.025f);
        Outline(p, x0 + e, y0 + e, W - 2 * e, H - 2 * e, Math.Max(1.5f, u / 200), RedLine);
        float ix = x0 + m, iy = y0 + m, iw = W - 2 * m, ih = H - 2 * m;

        RectangleF tanks, list, tri, chart, cells;
        if (W >= H * 1.6f)
        {
            float th = ih * 0.5f - m / 2;
            tanks = new RectangleF(ix, iy, iw * 0.55f, th);
            list = new RectangleF(ix + iw * 0.55f + m, iy, iw * 0.2f - m, th);
            tri = new RectangleF(ix + iw * 0.75f + m, iy, iw * 0.25f - m, th);
            chart = new RectangleF(ix, iy + th + m, iw * 0.56f, ih - th - m);
            cells = new RectangleF(ix + iw * 0.56f + m, iy + th + m, iw * 0.44f - m, ih - th - m);
        }
        else
        {
            float r1 = ih * 0.34f, r2 = ih * 0.33f, r3 = ih - r1 - r2 - 2 * m;
            tanks = new RectangleF(ix, iy, iw, r1);
            list = new RectangleF(ix, iy + r1 + m, iw * 0.5f - m / 2, r2);
            tri = new RectangleF(ix + iw * 0.5f + m / 2, iy + r1 + m, iw * 0.5f - m / 2, r2);
            chart = new RectangleF(ix, iy + r1 + r2 + 2 * m, iw * 0.56f - m / 2, r3);
            cells = new RectangleF(ix + iw * 0.56f + m / 2, iy + r1 + r2 + 2 * m, iw * 0.44f - m / 2, r3);
        }
        float lw = Math.Max(1, u / 260);
        DrawTanks(p, d, tanks, lw);
        DrawList(p, d, list, lw);
        DrawTri(p, d, fwd, tri, lw);
        if (history) DrawHistory(p, d, chart, lw);
        else DrawBurn(p, d, fwd, chart, lw, t);
        DrawCells(p, d, cells, lw);
    }

    /// <summary>A panel: the thin gauge on its left, the cream frame and a small title; returns the inside.</summary>
    private static RectangleF Panel(IPaint p, RectangleF r, float lw, string title, float gauge, Color gc)
    {
        float gw = Math.Max(5, Math.Min(r.Width * 0.035f, r.Height * 0.06f));
        Gauge(p, r.X, r.Y, gw, r.Height, gauge, gc, lw);
        var box = new RectangleF(r.X + gw * 1.6f, r.Y, r.Width - gw * 1.6f, r.Height);
        Outline(p, box.X, box.Y, box.Width, box.Height, lw * 1.3f, Cream);
        float tp = Math.Max(6, Math.Min(box.Height * 0.06f, box.Width * 0.045f));
        p.Text(title, box.X + tp * 0.8f, box.Y + tp * 0.4f, Math.Min(tp, (box.Width - tp) / (title.Length * 0.65f)), Dim, Align.Left, true);
        float pad = tp * 0.6f;
        return new RectangleF(box.X + pad, box.Y + tp * 1.6f, box.Width - 2 * pad, box.Height - tp * 1.6f - pad);
    }

    private static void Gauge(IPaint p, float x, float y, float w, float h, float f, Color c, float lw)
    {
        Capsule(p, x, y, w, h, Cream);
        Capsule(p, x + lw, y + lw, w - 2 * lw, h - 2 * lw, Bg);
        for (int i = 1; i < 12; i++) p.Rect(x + lw * 1.5f, y + i * h / 12, w * 0.25f, lw, Dim);
        if (float.IsNaN(f)) return;
        f = MathHelper.Clamp(f, 0, 1);
        float iw = w * 0.42f, top = y + w / 2 + (h - w) * (1 - f);
        Capsule(p, x + (w - iw) / 2, top, iw, y + h - w * 0.3f - top, c);
        p.Dot(x + w / 2, top, w * 0.32f, Cream);
    }

    private static void DrawTanks(IPaint p, Data d, RectangleF r, float lw)
    {
        var b = Panel(p, r, lw, d.PropName + " / O2 STORAGE", d.Water, Cyan);
        float lp = Math.Max(6, Math.Min(b.Height * 0.075f, b.Width * 0.03f));
        float cargoW = b.Width * 0.2f;
        float tankArea = b.Width - cargoW - lp;
        int n = Math.Max(1, d.Tanks.Count);
        float slot = tankArea / 5;
        float tw = Math.Min(slot * 0.55f, b.Height * 0.2f);
        float ty0 = b.Y + lp * 0.4f, ty1 = b.Bottom - lp * 2.6f;
        if (d.Tanks.Count == 0) p.Text("NO TANKS", b.X + tankArea / 2, b.Y + b.Height * 0.4f, lp * 1.4f, Dim, Align.Center, true);
        float prevX = float.NaN;
        for (int i = 0; i < d.Tanks.Count; i++)
        {
            var tk = d.Tanks[i];
            float cx = b.X + slot * (i + 0.5f) + (5 - n) * slot / 2;
            float x = cx - tw / 2;
            // plumbing from the last tank, a step up and down like the console's pipes
            if (!float.IsNaN(prevX))
            {
                float py1 = ty0 + (ty1 - ty0) * (i % 2 == 0 ? 0.25f : 0.55f), py2 = ty0 + (ty1 - ty0) * 0.8f;
                float a = prevX + tw / 2, z = x, mid = a + (z - a) * 0.4f;
                p.Line(a, py1, mid, py1, lw, Cream); p.Line(mid, py1, mid, py2, lw, Cream); p.Line(mid, py2, z, py2, lw, Cream);
            }
            prevX = cx;
            Capsule(p, x, ty0, tw, ty1 - ty0, Cream);
            Capsule(p, x + lw * 1.4f, ty0 + lw * 1.4f, tw - lw * 2.8f, ty1 - ty0 - lw * 2.8f, Mix(Bg, Orange, 0.1f));
            // the fill, from the bottom
            float inX = x + lw * 1.4f, inW = tw - lw * 2.8f, r0 = inW / 2;
            float top = ty0 + lw * 1.4f, bot = ty1 - lw * 1.4f;
            float fy = bot - (bot - top) * tk.Fill;
            Color fc = tk.Oxygen ? Mix(Bg, Cyan, 0.7f) : Mix(Bg, Orange, 0.8f);
            if (tk.Fill > 0.005f)
            {
                if (fy > bot - r0) p.Ellipse(inX + r0, bot - (bot - fy) / 2, r0 * 0.9f, (bot - fy) / 2, fc);
                else
                {
                    p.Dot(inX + r0, bot - r0, r0, fc);
                    float ry = Math.Max(fy, top + r0);
                    p.Rect(inX, ry, inW, bot - r0 - ry, fc);
                    if (fy < top + r0) p.Ellipse(inX + r0, top + r0, r0, Math.Max(0.5f, top + r0 - fy), fc);
                    // the console's hatching: darker stripes across the fill
                    for (float sy = bot - r0 * 0.6f; sy > ry; sy -= inW * 0.3f) p.Rect(inX, sy, inW, lw, Mix(fc, Bg, 0.35f));
                }
            }
            // dome lines and the level mark
            p.Rect(x + lw * 2, ty0 + tw / 2, tw - lw * 4, lw, Cream);
            p.Rect(x + lw * 2, ty1 - tw / 2, tw - lw * 4, lw, Cream);
            p.Rect(x - lw * 2, fy - lw, tw + lw * 4, lw * 2, Amber);
            float np = Math.Min(lp, slot * 0.96f / (Math.Max(1, tk.Name.Length) * 0.65f));
            p.Text(tk.Name, cx, ty1 + lp * 0.3f + (lp - np) / 2, np, Cream, Align.Center, true);
            p.Text((tk.Fill * 100).ToString("0", C) + "%", cx, ty1 + lp * 1.35f, lp, Amber, Align.Center, true);
        }
        // the cargo block on the right
        float bx = b.Right - cargoW;
        if (!float.IsNaN(prevX))
        {
            p.Line(prevX + tw / 2, ty0 + (ty1 - ty0) * 0.3f, bx, ty0 + (ty1 - ty0) * 0.3f, lw, Cream);
            p.Line(prevX + tw / 2, ty0 + (ty1 - ty0) * 0.8f, bx, ty0 + (ty1 - ty0) * 0.8f, lw, Cream);
        }
        p.Rect(bx, ty0, cargoW, ty1 - ty0, Cream);
        p.Rect(bx + lw * 1.4f, ty0 + lw * 1.4f, cargoW - lw * 2.8f, ty1 - ty0 - lw * 2.8f, Mix(Bg, Orange, 0.12f));
        if (!float.IsNaN(d.Cargo) && d.Cargo > 0)
        {
            float ch = (ty1 - ty0 - lw * 2.8f) * F(d.Cargo);
            p.Rect(bx + lw * 1.4f, ty1 - lw * 1.4f - ch, cargoW - lw * 2.8f, ch, Mix(Bg, Orange, 0.6f));
        }
        for (int k = 1; k < 3; k++) p.Rect(bx + lw * 2, ty0 + k * (ty1 - ty0) / 3, cargoW - lw * 4, lw, Cream);
        p.Text("CARGO", bx + cargoW / 2, ty1 + lp * 0.3f, lp, Cream, Align.Center, true);
        p.Text(float.IsNaN(d.Cargo) ? "--" : (d.Cargo * 100).ToString("0", C) + "%", bx + cargoW / 2, ty1 + lp * 1.35f, lp, Amber, Align.Center, true);
    }

    private static void DrawList(IPaint p, Data d, RectangleF r, float lw)
    {
        float load = F(Frac(d.Load, d.LoadMax));
        var b = Panel(p, r, lw, "SYSTEMS", d.LoadMax > 0 ? load : float.NaN, load > 0.9f ? Orange : Amber);
        int n = d.Systems.Length;
        float rowH = b.Height / (n + 0.6f);
        float pw = Math.Min(rowH * 1.9f, b.Width * 0.17f), ph = Math.Min(rowH * 0.62f, pw * 0.5f);
        float tp = Math.Min(rowH * 0.5f, (b.Width - 2.4f * pw) / 10 * 1.4f);
        float px2 = b.Right - pw, px1 = px2 - pw * 1.2f;
        p.Text("ON", px1 + pw / 2, b.Y, rowH * 0.4f, Dim, Align.Center, true);
        p.Text("OK", px2 + pw / 2, b.Y, rowH * 0.4f, Dim, Align.Center, true);
        for (int i = 0; i < n; i++)
        {
            var s = d.Systems[i];
            float y = b.Y + rowH * (i + 0.6f), cy = y + rowH / 2;
            bool none = s.Count == 0;
            p.Text(s.Name, b.X, cy - tp * 0.6f, tp, none ? Dim : Cream, Align.Left, false);
            p.Rect(b.X, cy + tp * 0.55f, Math.Min(px1 - b.X - pw * 0.2f, tp * s.Name.Length * 0.55f), lw * 0.8f, Dim);
            // on: cyan when all on, amber when some; ok: cream when none damaged, orange when some are
            Toggle(p, px1, cy - ph / 2, pw, ph, none ? 0 : s.On == s.Count ? 2 : s.On > 0 ? 1 : 0, Cyan, lw);
            Toggle(p, px2, cy - ph / 2, pw, ph, none ? 0 : s.Ok == s.Count ? 2 : 1, Cream, lw);
        }
    }

    /// <summary>A switch pill: 0 off, 1 partly (amber), 2 on.</summary>
    private static void Toggle(IPaint p, float x, float y, float w, float h, int state, Color on, float lw)
    {
        Capsule(p, x, y, w, h, Cream);
        Color fill = state == 2 ? on : state == 1 ? Orange : Bg;
        Capsule(p, x + lw, y + lw, w - 2 * lw, h - 2 * lw, fill);
        float kr = h * 0.32f, kx = state > 0 ? x + w - h / 2 : x + h / 2;
        p.Dot(kx, y + h / 2, kr, state > 0 ? Bg : Dim);
    }

    private static void DrawTri(IPaint p, Data d, MyCubeBlock fwd, RectangleF r, float lw)
    {
        float th = Math.Max(6, Math.Min(r.Height * 0.06f, r.Width * 0.05f));
        p.Text("RCS", r.X + th * 0.3f, r.Y, th, Dim, Align.Left, true);
        // turning, in the controller's frame, as a fraction of 1 rad/s
        var w = (Vector3D)(fwd?.CubeGrid?.Physics?.AngularVelocity ?? Vector3.Zero);
        var m = fwd?.WorldMatrix ?? MatrixD.Identity;
        double pitch = Vector3D.Dot(w, m.Right), yaw = Vector3D.Dot(w, m.Up), roll = Vector3D.Dot(w, m.Backward);
        var rot = new[] { (float)pitch, (float)yaw, (float)roll };
        string[] upL = { "FWD", "UP", "PRT" }, dnL = { "AFT", "DN", "STB" }, rUp = { "P+", "Y+", "R+" }, rDn = { "P-", "Y-", "R-" };
        float top = r.Y + th * 1.4f, gh = (r.Height - th * 1.4f) / 2;
        float colW = r.Width / 3;
        float side = Math.Min(colW * 0.56f, gh * 0.34f);
        for (int g = 0; g < 2; g++)
        {
            float gy = top + g * gh, bar = gy + gh / 2;
            p.Rect(r.X + colW * 0.15f, bar - lw, r.Width - colW * 0.3f, lw * 2, Cream);
            for (int k = 0; k < 3; k++)
            {
                float cx = r.X + colW * (k + 0.5f);
                float up = g == 0 ? (d.ThrustMax[k] > 0 ? d.Thrust[k] : -1) : F(rot[k]);
                float dn = g == 0 ? (d.ThrustMax[k + 3] > 0 ? d.Thrust[k + 3] : -1) : F(-rot[k]);
                Tri(p, cx, bar - gh * 0.27f, side, true, up, g == 0 ? upL[k] : rUp[k], lw);
                Tri(p, cx, bar + gh * 0.27f, side, false, dn, g == 0 ? dnL[k] : rDn[k], lw);
            }
        }
    }

    /// <summary>A lit triangle: f 0-1 how hard that way is working, below 0 when nothing can push that way.</summary>
    private static void Tri(IPaint p, float cx, float cy, float s, bool up, float f, string label, float lw)
    {
        float h = s * 0.87f;
        Color fill = f < 0 ? Bg : Mix(new Color(70, 48, 32), f > 0.85f ? Orange : Amber, 0.25f + 0.75f * f);
        p.Tri(cx, cy, s + lw * 3, h + lw * 3, up ? 0 : MathHelper.Pi, f < 0 ? Dim : Cream);
        p.Tri(cx, cy, s - lw * 0.5f, h - lw * 0.5f, up ? 0 : MathHelper.Pi, fill);
        float tp = s * 0.2f;
        p.Text(label, cx, cy + (up ? h * 0.08f : -h * 0.34f), tp, f > 0.45f ? Bg : f < 0 ? Dim : Cream, Align.Center, true);
    }

    /// <summary>The ruler under the chart: a row of dots and a red scale.</summary>
    private static float Ruler(IPaint p, RectangleF b, float lw, int dots)
    {
        float rh = b.Height * 0.14f, y = b.Bottom - rh;
        for (int i = 0; i < dots; i++)
        {
            float x = b.X + rh * 0.3f + i * (b.Width - rh * 0.6f) / (dots - 1);
            p.Dot(x, y + rh * 0.2f, rh * 0.11f, i % 6 == 0 ? GreenLamp : Cream);
        }
        float ly = y + rh * 0.62f;
        p.Rect(b.X, ly, b.Width, lw * 1.5f, RedLine);
        for (int i = 0; i <= 60; i++)
        {
            float x = b.X + i * b.Width / 60;
            p.Rect(x - lw / 2, ly, lw, i % 5 == 0 ? rh * 0.35f : rh * 0.18f, RedLine);
        }
        return y - rh * 0.25f;
    }

    private static void DrawHistory(IPaint p, Data d, RectangleF r, float lw)
    {
        var b = Panel(p, r, lw, "POWER HISTORY  2 MIN", F(Frac(d.Load, d.LoadMax)), Cyan);
        float bottom = Ruler(p, b, lw, 31);
        float tp = Math.Max(6, b.Height * 0.06f);
        var ch = new RectangleF(b.X + tp * 0.4f, b.Y + tp * 0.3f, b.Width - tp * 0.4f, bottom - b.Y - tp * 0.3f);
        // a scale of red dots on the left
        for (int i = 0; i < 12; i++) p.Dot(b.X, ch.Y + i * ch.Height / 11, lw * 1.2f, RedLine);
        if (d.History.Count == 0) { p.Text("SAMPLING", ch.Center.X, ch.Center.Y - tp / 2, tp, Dim, Align.Center, true); return; }
        float top = 0.001f;
        foreach (var h in d.History) top = Math.Max(top, Math.Max(h.Load, h.Max));
        top *= 1.1f;
        float cw = ch.Width / 60;
        int n = d.History.Count;
        float prevY = float.NaN;
        for (int i = 0; i < n; i++)
        {
            var h = d.History[i];
            float x = ch.Right - (n - i) * cw;
            float y = ch.Bottom - ch.Height * h.Load / top;
            float shade = 0.55f + 0.35f * (float)Math.Sin(i * 0.7) * 0.5f;
            p.Rect(x, y, cw + 0.5f, ch.Bottom - y, Mix(Bg, h.Load > h.Max * 0.9f ? Orange : Cyan, shade));
            // what can be made: the cream step line, with a dot where it changes
            float my = ch.Bottom - ch.Height * h.Max / top;
            if (!float.IsNaN(prevY) && Math.Abs(my - prevY) > 0.5f) { p.Rect(x - lw / 2, Math.Min(my, prevY), lw, Math.Abs(my - prevY), Cream); p.Dot(x, my, lw * 2.5f, Cream); }
            p.Rect(x, my - lw / 2, cw + 0.5f, lw * 1.2f, Cream);
            prevY = my;
        }
        float lx = ch.Right - n * cw;
        p.Dot(lx, prevY = ch.Bottom - ch.Height * d.History[0].Max / top, lw * 2.5f, Cream);
        if (ch.Width > tp * 16) p.Text("MAX " + ReactorApp.Power(d.LoadMax), ch.X + tp * 0.4f, ch.Y + tp * 0.2f, tp, Cream, Align.Left, true);
        p.Text("LOAD " + ReactorApp.Power(d.Load), ch.Right, ch.Y + tp * 0.2f, tp, Cyan, Align.Right, true);
        p.Rect(ch.Right - lw, ch.Y, lw * 1.5f, ch.Height, Amber);
    }

    /// <summary>
    /// The burn plan to stop: flip so the drives face the way you're going (guessed at half a radian a second), burn
    /// them till stopped; drawn as the speed over that time, the cyan columns under the phases' step lines.
    /// </summary>
    private static void DrawBurn(IPaint p, Data d, MyCubeBlock fwd, RectangleF r, float lw, double t)
    {
        var b = Panel(p, r, lw, "BURN PLAN  FULL STOP", float.NaN, Cyan);
        float bottom = Ruler(p, b, lw, 31);
        float tp = Math.Max(6, b.Height * 0.06f);
        var ch = new RectangleF(b.X + tp * 0.4f, b.Y + tp * 0.3f, b.Width - tp * 0.4f, bottom - b.Y - tp * 0.3f);
        for (int i = 0; i < 12; i++) p.Dot(b.X, ch.Y + i * ch.Height / 11, lw * 1.2f, RedLine);

        var v = (Vector3D)(fwd?.CubeGrid?.Physics?.LinearVelocity ?? Vector3.Zero);
        double speed = v.Length();
        if (speed < 0.5) { p.Text("STATIONARY", ch.Center.X, ch.Center.Y - tp, tp * 1.6f, Cream, Align.Center, true); return; }
        var m = fwd?.WorldMatrix ?? MatrixD.Identity;
        // the main burn: whatever pushes forward, with the nose turned to the way you're going (retrograde)
        double mass = Math.Max(1, d.Mass);
        double aMain = d.ThrustMax[0] / mass;
        double ang = Math.Acos(MathHelper.Clamp(Vector3D.Dot(m.Forward, -v / speed), -1, 1));
        double tFlip = ang > 0.1 ? ang / 0.5 : 0;
        double tBurn = aMain > 0.01 ? speed / aMain : double.NaN;
        // the stop the ship can do as it points now (dampeners), for comparison
        double aNow = 0;
        var dirs = new[] { m.Forward, m.Up, m.Left, m.Backward, m.Down, m.Right };
        var stop = -v / speed;
        for (int i = 0; i < 6; i++) aNow += d.ThrustMax[i] / mass * Math.Max(0, Vector3D.Dot(dirs[i], stop));
        double tNow = aNow > 0.01 ? speed / aNow : double.NaN;

        if (double.IsNaN(tBurn)) { p.Text("NO MAIN THRUST", ch.Center.X, ch.Center.Y - tp, tp * 1.6f, Orange, Align.Center, true); return; }
        double total = tFlip + tBurn;
        double span = total * 1.3;     // the dampeners' stop can be far longer: marked at the edge then
        float X(double s) => ch.X + ch.Width * 0.12f + (float)(s / span) * ch.Width * 0.85f;
        float Yv(double sp) => ch.Bottom - (float)(sp / speed) * ch.Height * 0.7f;
        double dFlip = speed * tFlip, dBurn = speed * tBurn / 2;

        // the speed profile: flat while flipping, falling through the burn
        int cols = 40;
        for (int i = 0; i < cols; i++)
        {
            double s0 = total * i / cols, s1 = total * (i + 1) / cols;
            double sp = s0 < tFlip ? speed : speed * Math.Max(0, 1 - (s0 - tFlip) / tBurn);
            float x0 = X(s0), x1 = X(s1), y = Yv(sp);
            float shade = 0.55f + 0.3f * (float)Math.Sin(i * 0.9 + t * 0.5) * 0.5f;
            p.Rect(x0, y, x1 - x0 + 0.5f, ch.Bottom - y, Mix(Bg, Cyan, shade));
        }
        // the phases: a step line each, starting lower as the plan goes on
        var steps = new List<(double At, double End, string Name, string Note)>();
        steps.Add((0, total, "NOW", ShipSpeed(speed)));
        if (tFlip > 0) steps.Add((0, tFlip, "FLIP", ReactorApp.Time(tFlip) + "  " + (ang * 180 / Math.PI).ToString("0", C) + "°"));
        steps.Add((tFlip, total, "BURN", ReactorApp.Time(tBurn) + "  " + (aMain / 9.81).ToString("0.00", C) + " g"));
        steps.Add((total, span, "STOP", ShipDist(dFlip + dBurn)));
        float stepH = Math.Max(tp * 1.6f, ch.Height * 0.32f / steps.Count);
        for (int i = 0; i < steps.Count; i++)
        {
            float y = ch.Y + tp * 1.6f + i * stepH;
            float xa = X(steps[i].At), xb = X(steps[i].End);
            p.Rect(xa, y - lw / 2, Math.Max(lw, xb - xa), lw * 1.3f, Cream);
            p.Dot(xa, y, lw * 2.6f, Cream);
            p.Text(steps[i].Name + "  " + steps[i].Note, xa + lw * 5, y - tp * 1.15f, tp, Cream, Align.Left, true);
            p.Rect(xa - lw / 2, y, lw, ch.Bottom - y, A(Cream, 0.35f));
        }
        if (!double.IsNaN(tNow))
        {
            float xn = X(Math.Min(tNow, span));
            p.Rect(xn - lw / 2, ch.Y + ch.Height * 0.3f, lw * 1.5f, ch.Height * 0.7f, Amber);
            p.Text((tNow > span ? "DAMPENERS > " : "DAMPENERS ") + ReactorApp.Time(tNow), xn - lw * 3, ch.Bottom - tp * 1.3f, tp, Amber, Align.Right, true);
        }
    }

    private static string ShipSpeed(double ms) => ms < 1000 ? ms.ToString("0.0", C) + " m/s" : (ms / 1000).ToString("0.00", C) + " km/s";
    private static string ShipDist(double m) => m < 1000 ? m.ToString("0", C) + " m" : m < 1e6 ? (m / 1000).ToString("0.0", C) + " km" : (m / 1e6).ToString("0.00", C) + " Mm";

    private static void DrawCells(IPaint p, Data d, RectangleF r, float lw)
    {
        float bat = F(Frac(d.BatStored, d.BatMax));
        bool draining = d.BatOut > d.BatIn;
        var b = Panel(p, r, lw, "BATTERY CELLS  " + (d.BatMax > 0 ? (bat * 100).ToString("0", C) + "%" + (draining ? " -" : " +") : "--"), d.BatMax > 0 ? bat : float.NaN, Amber);
        if (d.Cells.Count == 0) { p.Text("NO BATTERIES", b.Center.X, b.Center.Y, Math.Max(6, b.Height * 0.07f), Dim, Align.Center, true); return; }
        int n = d.Cells.Count;
        float bw = b.Width / Math.Max(n, 5);
        float tp = Math.Max(5, Math.Min(b.Height * 0.05f, bw * 0.4f));
        float x0 = b.X + (b.Width - bw * n) / 2;
        const int segs = 16;
        float top = b.Y + tp * 0.3f, bot = b.Bottom - tp * 1.3f, sh = (bot - top) / segs;
        for (int i = 0; i < n; i++)
        {
            float x = x0 + i * bw + bw * 0.1f, w = bw * 0.8f;
            Outline(p, x, top - lw * 2, w, bot - top + lw * 4, lw, Mix(Bg, Amber, 0.55f));
            int lit = (int)Math.Round(d.Cells[i] * segs);
            for (int k = 0; k < segs; k++)
            {
                float y = bot - (k + 1) * sh;
                Color c = k < lit ? Mix(Orange, Amber, k / (float)segs) : Off;
                if (k < lit && d.Cells[i] < 0.2f) c = RedLine;
                p.Rect(x + lw * 2, y + sh * 0.12f, w - lw * 4, sh * 0.76f, c);
            }
            p.Rect(x + w / 2 - lw / 2, top, lw, bot - top, Mix(Bg, Off, 0.5f));    // the chequered look: two columns of cells
            if (bw >= tp * 1.4f) p.Text((i + 1).ToString(C), x + w / 2, bot + tp * 0.2f, tp, Dim, Align.Center, true);
        }
    }

    // ------------------------------------------------------------------ the approach tunnel

    private static readonly Color Deep = new Color(6, 12, 38), Blue = new Color(70, 130, 255), Rail = new Color(40, 80, 200);
    private static readonly Color Tube = new Color(238, 228, 196), Marker = new Color(110, 170, 255);

    /// <summary>Draws the approach tunnel into W x H: frames fly past at the ship's speed, toward where it's heading.</summary>
    public static void DrawTunnel(IPaint p, Data d, MyCubeBlock fwd, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Color.Black);
        float u = Math.Min(W, H);
        float strip = u * 0.12f, top = u * 0.06f;
        float sx = x0 + u * 0.06f, sy = y0 + top, sw = W - u * 0.12f, sh = H - top - strip;
        float lw = Math.Max(1, u / 300);
        p.Rect(sx, sy, sw, sh, Deep);
        float cx = sx + sw / 2, cy = sy + sh / 2;

        var v = (Vector3D)(fwd?.CubeGrid?.Physics?.LinearVelocity ?? Vector3.Zero);
        double speed = v.Length();
        var m = fwd?.WorldMatrix ?? MatrixD.Identity;
        float ox = 0, oy = 0;
        bool back = false;
        if (speed > 0.5)
        {
            var dir = v / speed;
            ox = (float)Vector3D.Dot(dir, m.Right); oy = -(float)Vector3D.Dot(dir, m.Up);
            back = Vector3D.Dot(dir, m.Forward) < 0;
            if (back) { ox = -ox; oy = -oy; }       // flying backwards: the marker shows where you're going from (retrograde)
        }
        float vx = cx + ox * sw * 0.4f, vy = cy + oy * sh * 0.4f;

        // frames fly at a rate that grows with the root of the speed (about 2 a second at 100 m/s)
        double now = Now;
        double rate = speed > 0.5 ? Math.Min(4, 0.1 + Math.Sqrt(speed) / 5) : 0;
        if (d.PhaseAt >= 0) d.Phase += (back ? -rate : rate) * Math.Min(1, now - d.PhaseAt);
        d.PhaseAt = now;

        // star dots, scattered the same each time
        for (int i = 0; i < 70; i++)
        {
            float ha = Hash(i * 3 + 1), b2 = Hash(i * 3 + 2), br = Hash(i * 3 + 3);
            float tw = 0.5f + 0.5f * (float)Math.Sin(t * 1.5 + br * 20);
            p.Dot(sx + u * 0.02f + ha * (sw - u * 0.04f), sy + u * 0.02f + b2 * (sh - u * 0.04f), Math.Max(0.8f, u / 400 * (1 + br)), Mix(Deep, Blue, 0.25f + 0.55f * br * tw));
        }
        // the corridor: rails from the bottom corners and a line from the top to where you're heading
        p.Line(cx - sw * 0.24f, sy + sh, vx, vy, lw * 2, Rail);
        p.Line(cx + sw * 0.24f, sy + sh, vx, vy, lw * 2, Rail);
        p.Line(cx, sy, vx, vy, lw * 1.4f, Rail);

        // the frames, far ones first: depth z from 1 (the screen's edge) back to 1 + 6 x spacing
        const int rings = 6; const double spacing = 0.55;
        double frac = d.Phase - Math.Floor(d.Phase);
        var zs = new double[rings];
        for (int i = 0; i < rings; i++) zs[i] = 1 + (((i - frac) % rings + rings) % rings) * spacing;
        Array.Sort(zs); Array.Reverse(zs);
        float K = Math.Min(sw, sh / 0.86f) * 0.44f;
        foreach (var z in zs)
        {
            float near = (float)(1 / z), half = K * near;
            float fade = Math.Min(1, 0.25f + 1.1f * near);
            if (z > 1 + (rings - 1.1) * spacing) fade *= (float)((1 + rings * spacing - z) / (spacing * 1.1));
            if (z < 1.15) fade *= (float)((z - 1) / 0.15);                 // fade out as they pass the screen's edge
            if (fade <= 0.02f) continue;
            float rcx = vx + (cx - vx) * near, rcy = vy + (cy - vy) * near;
            float hw = half, hh = half * 0.86f, th = Math.Max(lw * 1.5f, u * 0.02f * near);
            Color c = Mix(Deep, Tube, fade);
            float l = rcx - hw, rr = rcx + hw, tp = rcy - hh, bt = rcy + hh, gap = hw * 0.22f;
            float g0 = rcy + hh * 0.05f, g1 = rcy + hh * 0.38f;
            p.Line(l, tp, rcx - gap, tp, th, c); p.Line(rcx + gap, tp, rr, tp, th, c);
            p.Line(l, bt, rr, bt, th, c);
            p.Line(l, tp, l, g0, th, c); p.Line(l, g1, l, bt, th, c);
            p.Line(rr, tp, rr, g0, th, c); p.Line(rr, g1, rr, bt, th, c);
            float dr = Math.Max(1, u * 0.008f * near);
            Color mc = Mix(Deep, Marker, fade);
            p.Dot(l, tp, dr, mc); p.Dot(rr, tp, dr, mc); p.Dot(l, bt, dr, mc); p.Dot(rr, bt, dr, mc);
        }
        // the ship's marker: an arrowhead going forward, a cross going backwards, a ring when holding still
        float ms = u * 0.035f;
        if (speed <= 0.5) { p.Dot(vx, vy, ms * 0.7f, Marker); p.Dot(vx, vy, ms * 0.45f, Deep); }
        else if (back) { p.Line(vx - ms, vy - ms, vx + ms, vy + ms, lw * 3, Amber); p.Line(vx - ms, vy + ms, vx + ms, vy - ms, lw * 3, Amber); }
        else
        {
            p.Tri(vx, vy, ms * 1.6f, ms * 1.6f, 0, new Color(190, 215, 255));
            p.Tri(vx, vy + ms * 0.08f, ms * 1.2f, ms * 1.2f, 0, new Color(90, 150, 255));
        }

        // the bezel with posts along the top
        float bw = Math.Max(2, u * 0.012f);
        Outline(p, sx - bw, sy - bw, sw + 2 * bw, sh + 2 * bw, bw, Tube);
        for (int i = 0; i < 9; i++)
        {
            float tx = sx + sw * 0.06f + i * sw * 0.88f / 8;
            p.Rect(tx - u * 0.006f, y0 + top * 0.15f, u * 0.012f, top * 0.45f, new Color(150, 160, 190));
        }
        p.Text(back ? "RETROGRADE" : "APPROACH", sx + bw * 2, sy + bw * 1.5f, u * 0.035f, A(Tube, 0.7f), Align.Left, true);

        // the strip under it: lamps for dampeners, docking and landing gear, and pills for speed and stop distance
        float ly = y0 + H - strip * 0.55f, lr = strip * 0.16f, lp = strip * 0.17f;
        bool blink = (t * 2) % 2 < 1.2;
        var lamps = new[] { ("DAMP", d.Dampeners), ("DOCK", d.Docked || d.DockReady && blink), ("GEAR", d.Gear) };
        for (int i = 0; i < 3; i++)
        {
            float lx = sx + lr * 1.4f + i * lr * 3.6f;
            p.Dot(lx, ly, lr, lamps[i].Item2 ? Tube : new Color(70, 70, 80));
            p.Text(lamps[i].Item1, lx, ly + lr * 1.1f, lp * 0.75f, Dim, Align.Center, true);
        }
        double a = 0;
        if (speed > 0.5 && d.Mass > 0)
        {
            var dirs = new[] { m.Forward, m.Up, m.Left, m.Backward, m.Down, m.Right };
            var stop = -v / speed;
            for (int i = 0; i < 6; i++) a += d.ThrustMax[i] / d.Mass * Math.Max(0, Vector3D.Dot(dirs[i], stop));
        }
        string spd = ShipSpeed(speed), stp = speed <= 0.5 ? "HOLD" : a > 0.01 ? "STOP " + ShipDist(speed * speed / (2 * a)) : "NO STOP";
        float pw = Math.Min(sw * 0.3f, u * 0.3f), ph = strip * 0.36f;
        Pill(p, sx + sw - pw * 2 - ph, ly - ph / 2, pw, ph, GreenLamp, spd);
        Pill(p, sx + sw - pw, ly - ph / 2, pw, ph, speed > 0.5 && a <= 0.01 ? Orange : Amber, stp);
    }

    private static void Pill(IPaint p, float x, float y, float w, float h, Color c, string text)
    {
        Capsule(p, x, y, w, h, c);
        float tp = Math.Min(h * 0.7f, w / Math.Max(4, text.Length) * 1.5f);
        p.Text(text, x + w / 2, y + (h - tp) / 2, tp, Bg, Align.Center, true);
    }

    private static float Hash(int i)
    {
        uint x = (uint)i * 2654435761u;
        x ^= x >> 13; x *= 0x5bd1e995; x ^= x >> 15;
        return (x & 0xFFFFFF) / (float)0x1000000;
    }

    // ------------------------------------------------------------------ shapes

    /// <summary>A rounded bar, ends round on its short side.</summary>
    internal static void Capsule(IPaint p, float x, float y, float w, float h, Color c)
    {
        if (w <= 0 || h <= 0) return;
        if (h > w)
        {
            float r = w / 2;
            p.Rect(x, y + r, w, h - w, c); p.Dot(x + r, y + r, r, c); p.Dot(x + r, y + h - r, r, c);
        }
        else
        {
            float r = h / 2;
            p.Rect(x + r, y, w - h, h, c); p.Dot(x + r, y + r, r, c); p.Dot(x + w - r, y + r, r, c);
        }
    }

    internal static void Outline(IPaint p, float x, float y, float w, float h, float th, Color c)
    {
        p.Rect(x, y, w, th, c); p.Rect(x, y + h - th, w, th, c);
        p.Rect(x, y, th, h, c); p.Rect(x + w - th, y, th, h, c);
    }
}
