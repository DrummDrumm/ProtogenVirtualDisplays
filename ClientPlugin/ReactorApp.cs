using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using HarmonyLib;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Blocks;
using Sandbox.Game.Entities.Cube;
using Sandbox.Game.EntityComponents;
using Sandbox.Game.GameSystems.TextSurfaceScripts;
using Sandbox.ModAPI.Ingame;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI.Ingame;
using VRage.Utils;
using VRageMath;
using IMySolarPanel = SpaceEngineers.Game.ModAPI.Ingame.IMySolarPanel;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The reactor screen: a power console after the reactor display in The Expanse. Three tapered green gauges (reactor
/// output, ship load, battery charge) with red readouts and warning lamps, beside the containment ring: its band lights
/// with the reactors' output, the bracket arcs either side show fuel (left) and battery (right), a lamp on top for each
/// reactor, and the core's dots for the fuel aboard, flickering faster the harder the reactors run. Drawn on a virtual
/// screen ("POWER - Reactor") and as an LCD script ("PG PWR Reactor") for the grid the screen is on.
/// </summary>
internal static class ReactorApp
{
    // ------------------------------------------------------------------ reading the ship

    internal sealed class Data
    {
        public long Grid;
        public double ListsAt = -100, ReadAt = -100;
        public readonly List<MyCubeBlock> Blocks = new List<MyCubeBlock>();
        public string Name = "";
        public int Reactors, ReactorsOn;
        /// <summary>MW: the reactors' output and what the switched-on ones can give.</summary>
        public float Out, Max;
        /// <summary>MWh of fuel left (the game's remaining capacity, which SDX2's reactors set to pellets plus unburnt fuel).</summary>
        public double Capacity;
        /// <summary>Fuel items in the reactors: pellets (ready to burn) and everything else (fuel canisters, uranium).</summary>
        public double Pellets, Fuel;
        public double InvVol, InvMax;
        public float BatStored, BatMax, BatIn, BatOut;
        public int Batteries;
        /// <summary>MW: everything the ship is drawing, and what all its producers can give.</summary>
        public float Load, LoadMax;
        /// <summary>Per reactor, up to 8: 2 working, 1 on with no fuel, 0 off or broken.</summary>
        public readonly List<int> Lamps = new List<int>();
    }

    internal static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();
    private static readonly Stopwatch clock = Stopwatch.StartNew();
    public static double Now => clock.Elapsed.TotalSeconds;

    public static Data Read(MyCubeGrid grid)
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
                    foreach (var b in g.GetFatBlocks())
                        if (b is IMyPowerProducer) d.Blocks.Add(b);
            }
            catch (Exception e) { Plugin.Log.Throttled("reactor app: block list failed: " + e.Message); }
            d.ReadAt = -100;
        }
        if (now - d.ReadAt > 1)
        {
            d.ReadAt = now;
            try { Sum(d, grid); } catch (Exception e) { Plugin.Log.Throttled("reactor app: reading the ship failed: " + e.Message); }
        }
        return d;
    }

    private static void Sum(Data d, MyCubeGrid grid)
    {
        d.Name = grid.DisplayName ?? "";
        d.Reactors = d.ReactorsOn = d.Batteries = 0;
        d.Out = d.Max = d.BatStored = d.BatMax = d.BatIn = d.BatOut = d.Load = d.LoadMax = 0;
        d.Capacity = d.Pellets = d.Fuel = d.InvVol = d.InvMax = 0;
        d.Lamps.Clear();
        foreach (var b in d.Blocks)
        {
            if (b == null || b.Closed) continue;
            var pp = (IMyPowerProducer)b;
            if (b is IMyReactor r)
            {
                d.Reactors++;
                bool working = b.IsFunctional && r.Enabled && r.IsWorking;
                if (b.IsFunctional)
                {
                    d.Out += r.CurrentOutput;
                    if (r.Enabled) d.Max += r.MaxOutput;
                    if (working) d.ReactorsOn++;
                    var src = b.Components.Get<MyResourceSourceComponent>();
                    if (src != null) d.Capacity += src.RemainingCapacityByType(MyResourceDistributorComponent.ElectricityId);
                }
                if (b.HasInventory && b.GetInventory(0) is Sandbox.Game.MyInventory inv)
                {
                    d.InvVol += (double)inv.CurrentVolume; d.InvMax += (double)inv.MaxVolume;
                    foreach (var it in inv.GetItems())
                    {
                        string sub = it.Content.SubtypeName ?? "";
                        if (sub.IndexOf("Pellet", StringComparison.OrdinalIgnoreCase) >= 0) d.Pellets += (double)it.Amount;
                        else d.Fuel += (double)it.Amount;
                    }
                }
                if (d.Lamps.Count < 8) d.Lamps.Add(working ? 2 : b.IsFunctional && r.Enabled ? 1 : 0);
                continue;
            }
            if (!b.IsFunctional) continue;
            if (b is IMyBatteryBlock bat)
            {
                d.Batteries++;
                d.BatStored += bat.CurrentStoredPower; d.BatMax += bat.MaxStoredPower;
                d.BatIn += bat.CurrentInput; d.BatOut += bat.CurrentOutput;
                if (bat.Enabled) d.LoadMax += bat.MaxOutput;
                continue;
            }
            d.Load += pp.CurrentOutput;
            if (pp.Enabled || b is IMySolarPanel) d.LoadMax += pp.MaxOutput;
        }
        d.Load += d.Out + d.BatOut;
        d.LoadMax += d.Max;
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>Where the screen draws to: a virtual screen's canvas or an LCD's sprite frame.</summary>
    internal interface IPaint
    {
        void Rect(float x, float y, float w, float h, Color c);
        void Dot(float cx, float cy, float r, Color c);
        /// <summary>A filled ellipse (a circle sprite stretched).</summary>
        void Ellipse(float cx, float cy, float rx, float ry, Color c);
        /// <summary>A line th pixels thick (a turned rectangle).</summary>
        void Line(float x1, float y1, float x2, float y2, float th, Color c);
        void Text(string s, float x, float y, float px, Color c, Align a, bool mono);
        /// <summary>A filled triangle w x h round (cx, cy), pointing up, turned rot radians.</summary>
        void Tri(float cx, float cy, float w, float h, float rot, Color c);
        /// <summary>A picture w x h round (cx, cy), turned rot radians, tinted c: hud is its texture path for the virtual
        /// screens, lcd its LCD sprite id ("" = none there).</summary>
        void Image(string hud, string lcd, float cx, float cy, float w, float h, float rot, Color c);
    }

    internal static readonly CultureInfo C = CultureInfo.InvariantCulture;
    // the console's colours
    private static readonly Color Back = new Color(9, 11, 22), Panel = new Color(17, 20, 36), Edge = new Color(44, 52, 82);
    private static readonly Color Green = new Color(120, 236, 96), GreenTop = new Color(214, 255, 190), GreenOff = new Color(26, 54, 34);
    private static readonly Color Red = new Color(236, 92, 80), RedHot = new Color(255, 184, 170), RedOff = new Color(70, 24, 30);
    private static readonly Color Orange = new Color(255, 150, 60), Cream = new Color(232, 222, 196), Ink = new Color(30, 22, 26);
    private static readonly Color Core = new Color(26, 9, 18), Label = new Color(150, 160, 196);

    internal static Color A(Color c, float a) => new Color(c.R, c.G, c.B, (int)MathHelper.Clamp(a * 255, 0, 255));
    internal static Color Mix(Color a, Color b, float t) => new Color((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t), (int)(a.A + (b.A - a.A) * t));
    internal static float F(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : (float)Math.Max(0, Math.Min(1, v));
    internal static double Frac(double a, double b) => b > 0 ? a / b : double.NaN;

    internal static string Power(double mw) => mw >= 1000 ? (mw / 1000).ToString("0.00", C) + " GW" : mw >= 1 ? mw.ToString(mw < 100 ? "0.0" : "0", C) + " MW" : (mw * 1000).ToString("0", C) + " kW";

    internal static string Time(double s)
    {
        if (double.IsNaN(s) || double.IsInfinity(s) || s < 0) return "--";
        if (s < 60) return s.ToString("0", C) + " s";
        if (s < 3600) return ((int)(s / 60)).ToString(C) + " m " + ((int)(s % 60)).ToString("00", C) + " s";
        if (s < 360000) return ((int)(s / 3600)).ToString(C) + " h " + ((int)(s % 3600 / 60)).ToString("00", C) + " m";
        return ((int)(s / 86400)).ToString(C) + " days";
    }

    /// <summary>Draws the reactor screen into W x H (pixels), at t seconds (for the flicker).</summary>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t, bool background)
    {
        float u = Math.Min(W, H);
        float m = Math.Max(2, u * 0.035f);
        if (background) p.Rect(x0, y0, W, H, Back);

        var lv = new Levels(d);
        float outF = lv.Out, loadF = lv.Load, batF = lv.Bat, fuelF = lv.Fuel;
        double secs = lv.Secs;
        bool lowFuel = lv.LowFuel, overload = lv.Overload, lowBat = lv.LowBat;

        // title strip
        float th = Math.Max(10, H * 0.085f);
        p.Rect(x0, y0, W, th, Panel);
        p.Rect(x0, y0 + th - Math.Max(1, u / 220), W, Math.Max(1, u / 220), A(Red, 0.7f));
        float tpx = Math.Min(th * 0.62f, W / 13f);
        p.Text("REACTOR", x0 + m, y0 + (th - tpx) / 2, tpx, Cream, Align.Left, false);
        string right = d.Reactors == 0 ? "NO REACTORS" : d.ReactorsOn + "/" + d.Reactors + " ONLINE";
        p.Text(right, x0 + W - m, y0 + (th - tpx * 0.8f) / 2, tpx * 0.8f, d.ReactorsOn < d.Reactors ? Orange : Label, Align.Right, true);

        float top = y0 + th + m, bodyH = H - th - 2 * m;
        bool wide = W >= H * 1.25f;
        RectangleF bars, ring;
        if (wide)
        {
            float bw = (W - 3 * m) * 0.42f;
            bars = new RectangleF(x0 + m, top, bw, bodyH);
            ring = new RectangleF(x0 + 2 * m + bw, top, W - 3 * m - bw, bodyH);
        }
        else
        {
            float rh = bodyH * 0.58f;
            ring = new RectangleF(x0 + m, top, W - 2 * m, rh);
            bars = new RectangleF(x0 + m, top + rh + m, W - 2 * m, bodyH - rh - m);
        }

        DrawBars(p, d, bars, u, outF, loadF, batF, lowFuel, overload, lowBat, t);
        DrawRing(p, d, ring, u, outF, fuelF, batF, secs, lowFuel || overload || lowBat, t);
    }

    /// <summary>The numbers both reactor screens show, 0-1, and the warnings.</summary>
    internal readonly struct Levels
    {
        public readonly float Out, Load, Bat, Fuel;
        /// <summary>Seconds the fuel lasts at the present output (NaN when idle).</summary>
        public readonly double Secs;
        public readonly bool LowFuel, Overload, LowBat;

        public Levels(Data d)
        {
            Out = F(Frac(d.Out, d.Max));
            Load = F(Frac(d.Load, d.LoadMax));
            double bat = Frac(d.BatStored, d.BatMax);
            Bat = F(bat);
            // by volume, square-rooted so a little fuel still shows
            Fuel = d.InvMax > 0 ? (float)Math.Max(d.InvVol > 0 ? 0.04 : 0, Math.Min(1, Math.Sqrt(d.InvVol / d.InvMax))) : 0;
            Secs = d.Out > 0.0001 ? d.Capacity / d.Out * 3600 : double.NaN;
            LowFuel = d.Reactors > 0 && (d.Capacity <= 0.0001 || Secs < 1800);
            Overload = Load > 0.9f;
            LowBat = d.BatMax > 0 && bat < 0.2 && d.BatOut > d.BatIn;
        }
    }

    private static void Frame(IPaint p, RectangleF r, float u)
    {
        float e = Math.Max(1, u / 240);
        p.Rect(r.X, r.Y, r.Width, r.Height, Edge);
        p.Rect(r.X + e, r.Y + e, r.Width - 2 * e, r.Height - 2 * e, Panel);
    }

    private static void DrawBars(IPaint p, Data d, RectangleF r, float u, float outF, float loadF, float batF, bool lowFuel, bool overload, bool lowBat, double t)
    {
        Frame(p, r, u);
        float pad = Math.Max(2, Math.Min(r.Width, r.Height) * 0.06f);
        float slot = (r.Width - 2 * pad) / 3, ih = r.Height - 2 * pad;
        float barH = ih * 0.54f, barY = r.Y + pad;
        float pillY = barY + barH + ih * 0.04f, pillH = ih * 0.12f;
        float labY = pillY + pillH + ih * 0.015f, labPx = ih * 0.07f;
        float lr = Math.Min(ih * 0.04f, slot * 0.07f);
        float lampCy = r.Y + r.Height - pad - lr;

        var vals = new[] { outF, loadF, batF };
        var names = new[] { "REACTOR", "LOAD", "BATTERY" };
        var text = new[]
        {
            d.Reactors > 0 ? Power(d.Out) : "--",
            Power(d.Load),
            d.BatMax > 0 ? (batF * 100).ToString("0", C) + "%" : "--",
        };
        var warn = new[] { lowFuel, overload, lowBat };
        bool blink = (t * 2) % 2 < 1.2;

        for (int i = 0; i < 3; i++)
        {
            float sx = r.X + pad + slot * i, cx = sx + slot / 2;
            float maxW = slot * 0.8f;
            const int n = 20;
            float segH = barH / n;
            Color lit = warn[i] ? Orange : Green;
            int litCount = (int)Math.Round(vals[i] * n);
            for (int k = 0; k < n; k++)
            {
                float f = (k + 0.5f) / n;                       // 0 at the bottom
                float wf = i % 2 == 0 ? 0.5f + 0.5f * f : 1f - 0.5f * f;   // wide top, narrow top, wide top: the console's W
                float w = maxW * wf, y = barY + barH - (k + 1) * segH;
                Color col = k < litCount ? (k == litCount - 1 ? Mix(lit, GreenTop, 0.6f) : lit) : GreenOff;
                p.Rect(cx - w / 2, y + segH * 0.12f, w, segH * 0.76f, col);
            }
            // readout pill
            float pw = slot * 0.9f;
            p.Rect(cx - pw / 2, pillY, pw, pillH, warn[i] && blink ? Orange : Red);
            p.Rect(cx - pw / 2 + pillH * 0.12f, pillY + pillH * 0.12f, pw - pillH * 0.24f, pillH * 0.76f, Mix(Red, RedHot, 0.15f));
            float vpx = Math.Min(pillH * 0.62f, pw / Math.Max(4, text[i].Length) * 1.45f);
            p.Text(text[i], cx, pillY + (pillH - vpx) / 2, vpx, Color.White, Align.Center, true);
            p.Text(names[i], cx, labY, Math.Min(labPx, slot / 7 * 1.5f), Label, Align.Center, false);   // one size for all three ("BATTERY" fits)
        }

        // warning lamps: fuel, overload, battery
        var lamps = new[] { ("FUEL", lowFuel), ("LOAD", overload), ("BATT", lowBat) };
        float lpx = Math.Min(lr * 2.2f, slot * 0.5f / 2.8f);
        for (int i = 0; i < 3; i++)
        {
            // lamp and label centred under the gauge (the label about 0.7 em a letter)
            float groupW = lr * 2.8f + lpx * 2.8f;
            float cx = r.X + pad + slot * i + (slot - groupW) / 2 + lr, cy = lampCy;
            bool on = lamps[i].Item2 && blink;
            if (on) p.Dot(cx, cy, lr * 1.8f, A(Orange, 0.3f));
            p.Dot(cx, cy, lr, on ? Orange : lamps[i].Item2 ? Mix(Orange, Panel, 0.5f) : Mix(Orange, Panel, 0.82f));
            p.Text(lamps[i].Item1, cx + lr * 1.8f, cy - lpx * 0.55f, lpx, lamps[i].Item2 ? Orange : Label, Align.Left, false);
        }
    }

    private static void DrawRing(IPaint p, Data d, RectangleF r, float u, float outF, float fuelF, float batF, double secs, bool alarm, double t)
    {
        Frame(p, r, u);
        float pillH = r.Height * 0.09f;
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        float R = Math.Min(r.Width * 0.5f / 1.3f, (r.Height - 2 * pillH - u * 0.06f) * 0.5f / 1.14f);
        if (R < 4) return;
        bool on = d.ReactorsOn > 0;

        // top and bottom labels (the cream bar and the red strip on the console)
        float pw = Math.Min(r.Width * 0.62f, R * 2.2f), py = r.Y + u * 0.02f;
        p.Rect(cx - pw / 2, py, pw, pillH, Cream);
        string core = d.Reactors == 0 ? "NO CORE" : "CORE " + (outF * 100).ToString("0", C) + "%";
        float cpx = Math.Min(pillH * 0.66f, pw / core.Length * 1.5f);
        p.Text(core, cx, py + (pillH - cpx) / 2, cpx, Ink, Align.Center, false);

        float by = r.Y + r.Height - u * 0.02f - pillH;
        p.Rect(cx - pw / 2, by, pw, pillH, A(Red, 0.35f));
        string left = d.Reactors == 0 ? "NO REACTORS" : !on ? (d.Capacity <= 0.0001 ? "NO FUEL" : "REACTORS OFF") : d.Out < 0.0001 ? "IDLE" : "FUEL " + Time(secs);
        float lpx = Math.Min(pillH * 0.66f, pw / left.Length * 1.5f);
        p.Text(left, cx, by + (pillH - lpx) / 2, lpx, alarm ? Orange : RedHot, Align.Center, true);

        // glow and the containment band
        p.Dot(cx, cy, R * 1.06f, A(Red, 0.12f));
        p.Dot(cx, cy, R, on ? Red : RedOff);
        p.Dot(cx, cy, R * 0.94f, on ? Mix(Red, RedHot, 0.55f) : Mix(RedOff, Red, 0.25f));
        p.Dot(cx, cy, R * 0.90f, on ? Red : RedOff);
        p.Dot(cx, cy, R * 0.84f, Core);

        // the band lights round from the bottom with the output, a bright spot running round it
        const int bandN = 48;
        int bandLit = (int)Math.Round(outF * bandN);
        double sweep = (t * (0.15 + outF * 0.6)) % 1.0;
        for (int i = 0; i < bandN; i++)
        {
            double a = Math.PI / 2 + (i + 0.5) / bandN * Math.PI * 2;   // from the bottom, clockwise on screen
            float bx = cx + (float)Math.Cos(a) * R * 0.92f, byy = cy + (float)Math.Sin(a) * R * 0.92f;
            bool lit = i < bandLit;
            float near = (float)Math.Abs(((i + 0.5) / bandN - sweep + 1.5) % 1.0 - 0.5);
            Color c = lit ? Mix(RedHot, Color.White, near < 0.04f ? 0.8f : 0.1f) : A(Core, 0.55f);
            p.Dot(bx, byy, R * 0.028f, c);
        }

        // bracket arcs either side: fuel on the left, battery on the right, filling from the bottom
        BracketArc(p, cx, cy, R, Math.PI, fuelF, true);
        BracketArc(p, cx, cy, R, 0, d.BatMax > 0 ? batF : 0, d.BatMax > 0);

        // reactor lamps on top
        int lampN = Math.Max(1, d.Lamps.Count);
        for (int i = 0; i < lampN; i++)
        {
            double a = -Math.PI / 2 + (lampN == 1 ? 0 : (i / (lampN - 1.0) - 0.5) * 1.1);
            float lx = cx + (float)Math.Cos(a) * R * 1.12f, ly = cy + (float)Math.Sin(a) * R * 1.12f;
            int s = i < d.Lamps.Count ? d.Lamps[i] : 0;
            Color c = s == 2 ? new Color(200, 255, 200) : s == 1 ? Orange : RedOff;
            float lr = R * 0.045f;
            if (s == 2) p.Dot(lx, ly, lr * 1.9f, A(Green, 0.25f));
            p.Dot(lx, ly, lr, c);
        }

        // the core: dots on a hex grid, lit from the middle out with the fuel aboard, flickering with the output
        float sp = R * 0.2f, dr = R * 0.068f, lim = R * 0.74f;
        var dots = Grid(sp, lim);
        int litDots = (int)Math.Round(fuelF * dots.Count);
        double speed = 1.5 + outF * 6;
        for (int i = 0; i < dots.Count; i++)
        {
            var v = dots[i];
            float dx = cx + v.X, dy = cy + v.Y;
            if (i < litDots && on)
            {
                float fl = 0.55f + 0.45f * (float)Math.Sin(t * speed + i * 2.399);
                fl = 0.35f + 0.65f * (0.3f + 0.7f * outF) * fl;
                p.Dot(dx, dy, dr * 1.7f, A(Red, 0.22f * fl));
                p.Dot(dx, dy, dr, Mix(Red, RedHot, fl));
            }
            else p.Dot(dx, dy, dr, i < litDots ? Mix(RedOff, Red, 0.5f) : RedOff);
        }

        // an alarm lamp low on the right, as on the console
        if (alarm && (t * 2) % 2 < 1.2)
        {
            float ax = r.X + r.Width - u * 0.06f, ay = r.Y + r.Height - pillH - u * 0.07f;
            p.Dot(ax, ay, u * 0.05f, A(Orange, 0.3f));
            p.Dot(ax, ay, u * 0.03f, Orange);
        }
    }

    private static void BracketArc(IPaint p, float cx, float cy, float R, double mid, float f, bool used)
    {
        const int n = 14;
        double span = 1.0;      // radians each way of mid
        int lit = (int)Math.Round(f * n);
        for (int i = 0; i < n; i++)
        {
            // i = 0 at the bottom
            double k = (i + 0.5) / n;
            double a = mid == 0 ? span - k * 2 * span : Math.PI - span + k * 2 * span;
            float x = cx + (float)Math.Cos(a) * R * 1.17f, y = cy + (float)Math.Sin(a) * R * 1.17f;
            Color c = !used ? A(RedOff, 0.6f) : i < lit ? (i == lit - 1 ? RedHot : Red) : RedOff;
            p.Dot(x, y, R * 0.062f, c);
        }
    }

    private static readonly Dictionary<int, List<Vector2>> grids = new Dictionary<int, List<Vector2>>();

    /// <summary>Hex grid points inside a circle, nearest the middle first.</summary>
    private static List<Vector2> Grid(float sp, float lim)
    {
        // kept at unit spacing, scaled on the way out
        int key = (int)(lim / sp * 1000);
        if (!grids.TryGetValue(key, out var list)) grids[key] = list = UnitGrid(lim / sp);
        var scaled = new List<Vector2>(list.Count);
        foreach (var v in list) scaled.Add(v * sp);
        return scaled;
    }

    private static List<Vector2> UnitGrid(float l)
    {
        var list = new List<Vector2>();
        int rows = (int)Math.Ceiling(l / 0.866f) + 1;
        for (int row = -rows; row <= rows; row++)
        {
            float y = row * 0.866f, off = (row & 1) != 0 ? 0.5f : 0;
            for (int col = -rows - 1; col <= rows + 1; col++)
            {
                var v = new Vector2(col + off, y);
                if (v.Length() <= l) list.Add(v);
            }
        }
        list.Sort((a, b) => a.LengthSquared().CompareTo(b.LengthSquared()));
        return list;
    }

    // ------------------------------------------------------------------ the two places it's drawn

    /// <summary>On a virtual screen: the console, or the hologram.</summary>
    public static void DrawVd(VdCanvas c, MyCockpit seat, float W, float H, bool holo = false)
    {
        if (seat?.CubeGrid == null) return;
        var d = Read(seat.CubeGrid);
        if (holo) ReactorHolo.Draw(new VdPaint(c, W, H), d, 0, 0, W, H, Now, true);
        else Draw(new VdPaint(c, W, H), d, 0, 0, W, H, Now, true);
    }

    /// <summary>On a virtual screen: the ship console (burn plan or power history) or the approach tunnel.</summary>
    public static void DrawConsoleVd(IPaint p, MyCockpit seat, RectangleF box, int which)
    {
        float x = box.X, y = box.Y, W = box.Width, H = box.Height;
        if (seat?.CubeGrid == null) return;
        if (which >= 25 && which <= 34) { Cockpit.Draw(p, Cockpit.Read(seat.CubeGrid, seat), which - 25, x, y, W, H, Now); return; }
        if (which == 12) { FireControl.Draw(p, FireControl.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which >= 20 && which <= 24) { Avionics.Draw(p, Avionics.Read(seat.CubeGrid, seat), which - 20, x, y, W, H, Now); return; }
        if (which >= 17 && which <= 19) { Services.DrawPart(p, Services.Read(seat.CubeGrid), which - 16, x, y, W, H, Now); return; }
        if (which == 16) { Services.Draw(p, Services.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 14) { FeedControl.Draw(p, FeedControl.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 15) { FeedControl.DrawView(p, FeedControl.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 13) { FireControl.DrawScope(p, FireControl.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 10 || which == 11) { MasterControl.Draw(p, MasterControl.Read(seat.CubeGrid), x, y, W, H, Now, which == 11); return; }
        if (which == 8) { HullConsole.Draw(p, HullConsole.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 9) { PowerGrid.Draw(p, PowerGrid.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 7) { ReactionMonitor.Draw(p, DriveStatus.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 6) { CommsConsole.Draw(p, CommsConsole.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 4) { WeaponStatus.Draw(p, WeaponStatus.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 5) { WeaponStatus.DrawRail(p, WeaponStatus.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        if (which == 3) { DriveStatus.Draw(p, DriveStatus.Read(seat.CubeGrid), x, y, W, H, Now); return; }
        var d = ShipConsole.Read(seat.CubeGrid, seat);
        if (which == 2) ShipConsole.DrawTunnel(p, d, seat, x, y, W, H, Now);
        else ShipConsole.Draw(p, d, seat, x, y, W, H, Now, which == 1);
    }

    /// <summary>A painter onto a virtual screen of that size.</summary>
    public static IPaint Vd(VdCanvas c, float w, float h) => new VdPaint(c, w, h);

    /// <summary>How solid an app's own full-screen colour is on a virtual screen: the seat's Background setting (0-1).</summary>
    public static float VdBackdrop = 1f;

    private sealed class VdPaint : IPaint, Cockpit.IZones
    {
        public void Zone(float x, float y, float w, float h, int fn) =>
            c.Zones.Add(new VdCanvas.ClickZone(new RectangleF(x, y + c.OffsetY, w, h), seat => Cockpit.Press(seat, fn), null));
        public void Press(float x, float y, float w, float h, Action press) =>
            c.Zones.Add(new VdCanvas.ClickZone(new RectangleF(x, y + c.OffsetY, w, h), _ => press(), null));
        public void Wheel(float x, float y, float w, float h, Action<int> turn) => c.Wheels.Add((new RectangleF(x, y + c.OffsetY, w, h), turn));
        private readonly VdCanvas c;
        private readonly float sw, sh;
        public VdPaint(VdCanvas c, float w, float h) { this.c = c; sw = w; sh = h; }
        // a rect over the whole screen is the app's backdrop: as solid as the Background setting, like every other screen's
        public void Rect(float x, float y, float w, float h, Color col) =>
            c.Rect(x, y, w, h, x <= 0.5f && y <= 0.5f && x + w >= sw - 0.5f && y + h >= sh - 0.5f ? A(col, col.A / 255f * VdBackdrop) : col);
        public void Dot(float cx, float cy, float r, Color col) => c.Circle(cx, cy, r, r, col);
        public void Ellipse(float cx, float cy, float rx, float ry, Color col) => c.Circle(cx, cy, rx, ry, col);
        public void Line(float x1, float y1, float x2, float y2, float th, Color col)
        {
            float dx = x2 - x1, dy = y2 - y1, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) return;
            c.Rect((x1 + x2) / 2 - len / 2, (y1 + y2) / 2 - th / 2, len, th, col, (float)Math.Atan2(dy, dx));
        }
        public void Text(string s, float x, float y, float px, Color col, Align a, bool mono) => c.Text(s, x, y, px, col, a, mono);
        public void Tri(float cx, float cy, float w, float h, float rot, Color col) => c.Sprite(@"Textures\Sprites\Triangle.dds", cx - w / 2, cy - h / 2, w, h, col, rot);
        public void Image(string hud, string lcd, float cx, float cy, float w, float h, float rot, Color col)
        {
            if (!string.IsNullOrEmpty(hud)) c.Sprite(hud, cx - w / 2, cy - h / 2, w, h, col, rot);
        }
    }
}

/// <summary>
/// Adds "PG PWR Reactor", "PG PWR Reactor holo" and the other screens to every LCD's script list (LCD panels, cockpit and PB screens). It shows the grid the screen
/// is on, only to a player who can use that screen, and runs on this PC only. Other players see the screen blank, and the game of a player without the plugin who can use the
/// screen sets it back to no script for everyone when it comes into their view (MyTextPanelComponent.SelectScriptToDraw):
/// that is the game's way with any script it doesn't know.
/// </summary>
internal static class ReactorLcd
{
    public const string Id = "ProtogenVirtualDisplays.Reactor", HoloId = "ProtogenVirtualDisplays.ReactorHolo";
    public const string ConsoleId = "ProtogenVirtualDisplays.ShipConsole", ConsolePowerId = "ProtogenVirtualDisplays.ShipConsolePower", TunnelId = "ProtogenVirtualDisplays.Approach", DrivesId = "ProtogenVirtualDisplays.DriveStatus", WeaponsId = "ProtogenVirtualDisplays.Weapons", RailgunId = "ProtogenVirtualDisplays.Railgun", CommsId = "ProtogenVirtualDisplays.Comms", ReactionId = "ProtogenVirtualDisplays.ReactionMonitor", HullId = "ProtogenVirtualDisplays.HullConsole", PowerGridId = "ProtogenVirtualDisplays.PowerGrid", MasterId = "ProtogenVirtualDisplays.MasterControl", Master2Id = "ProtogenVirtualDisplays.MasterControl2", FireId = "ProtogenVirtualDisplays.FireControl", ScopeId = "ProtogenVirtualDisplays.TargetScope", FeedId = "ProtogenVirtualDisplays.FeedControl", FeedViewId = "ProtogenVirtualDisplays.FeedView", ServicesId = "ProtogenVirtualDisplays.Services", SvcAirId = "ProtogenVirtualDisplays.ServicesAir", SvcListId = "ProtogenVirtualDisplays.ServicesList", SvcTanksId = "ProtogenVirtualDisplays.ServicesTanks", AviFlightId = "ProtogenVirtualDisplays.AviFlight", AviDrivesId = "ProtogenVirtualDisplays.AviDrives", AviSensorsId = "ProtogenVirtualDisplays.AviSensors", AviSystemsId = "ProtogenVirtualDisplays.AviSystems", AviStripId = "ProtogenVirtualDisplays.AviStrip", CkOhlId = "ProtogenVirtualDisplays.CockpitOverheadL", CkOhrId = "ProtogenVirtualDisplays.CockpitOverheadR", CkThrustId = "ProtogenVirtualDisplays.CockpitThrust", CkTelemetryId = "ProtogenVirtualDisplays.CockpitTelemetry", CkDockId = "ProtogenVirtualDisplays.CockpitDocking", CkReticleId = "ProtogenVirtualDisplays.CockpitReticle", CkBoardId = "ProtogenVirtualDisplays.CockpitBoard", CkScannerId = "ProtogenVirtualDisplays.CockpitScanner", CkAllId = "ProtogenVirtualDisplays.Cockpit", CkColumnsId = "ProtogenVirtualDisplays.CockpitColumns";
    // short enough for the cockpit screens' App list: PG = Protogen, then the group (SHIP, PWR power, DRV drives, WPN weapons,
    // NAV, AVI avionics, CKPT cockpit, SVC services) and the screen
    private static readonly (string Id, string Name)[] Consoles =
    {
        (ConsoleId, "PG SHIP Console"),
        (ConsolePowerId, "PG SHIP Console+Pwr"),
        (HullId, "PG SHIP Hull"),
        (Id, "PG PWR Reactor"),
        (HoloId, "PG PWR Reactor holo"),
        (PowerGridId, "PG PWR Distribution"),
        (MasterId, "PG PWR Master ctrl"),
        (Master2Id, "PG PWR Master ctrl+Rx"),
        (DrivesId, "PG DRV Status"),
        (ReactionId, "PG DRV Reaction mon"),
        (FeedId, "PG DRV Feed ctrl"),
        (FeedViewId, "PG DRV Feed view"),
        (WeaponsId, "PG WPN Status"),
        (FireId, "PG WPN Fire ctrl"),
        (RailgunId, "PG WPN Railgun"),
        (ScopeId, "PG WPN Target scope"),
        (TunnelId, "PG NAV Approach"),
        (CommsId, "PG NAV Comms"),
        (AviFlightId, "PG AVI Flight"),
        (AviDrivesId, "PG AVI Drives"),
        (AviSensorsId, "PG AVI Sensors"),
        (AviSystemsId, "PG AVI Systems"),
        (AviStripId, "PG AVI All four"),
        (CkOhlId, "PG CKPT Overhead L"),
        (CkOhrId, "PG CKPT Overhead R"),
        (CkThrustId, "PG CKPT Thrust"),
        (CkTelemetryId, "PG CKPT Telemetry"),
        (CkDockId, "PG CKPT Docking"),
        (CkReticleId, "PG CKPT Reticle"),
        (CkBoardId, "PG CKPT Prop board"),
        (CkScannerId, "PG CKPT Scanner"),
        (CkColumnsId, "PG CKPT Reserve cols"),
        (CkAllId, "PG CKPT Whole console"),
        (ServicesId, "PG SVC Panel"),
        (SvcAirId, "PG SVC Air+doors"),
        (SvcListId, "PG SVC List"),
        (SvcTanksId, "PG SVC Tanks"),
    };
    private static bool registered;

    private static readonly AccessTools.FieldRef<MyTextSurfaceScriptFactory, Dictionary<string, MyTextSurfaceScriptFactory.ScriptInfo>> Scripts =
        AccessTools.FieldRefAccess<MyTextSurfaceScriptFactory, Dictionary<string, MyTextSurfaceScriptFactory.ScriptInfo>>("m_scripts");

    public static void Register()
    {
        var factory = MyTextSurfaceScriptFactory.Instance;
        if (factory == null) return;
        try
        {
            var dict = Scripts(factory);
            foreach (var (id, name) in Panels.WithPanels(Consoles))
                dict[id] = new MyTextSurfaceScriptFactory.ScriptInfo { Id = id, DisplayName = MyStringId.GetOrCompute(name), Type = typeof(ReactorLcdScript) };
            registered = true;
        }
        catch (Exception e) { Plugin.Log.Throttled("couldn't add the reactor LCD script: " + e.Message); }
    }

    public static void Update()
    {
        if (!registered && MyTextSurfaceScriptFactory.Instance != null) Register();
    }

    /// <summary>The game rebuilds its LCD script list when a world loads; add ours right after.</summary>
    [HarmonyPatch(typeof(MyTextSurfaceScriptFactory), nameof(MyTextSurfaceScriptFactory.LoadScripts))]
    internal static class LoadScriptsPatch
    {
        private static void Postfix()
        {
            registered = false;
            Register();
        }
    }
}

/// <summary>One LCD screen showing the reactor console or hologram of the grid it's on.</summary>
public class ReactorLcdScript : MyTSSCommon
{
    private readonly LcdPaint paint;

    public ReactorLcdScript(IMyTextSurface surface, IMyCubeBlock block, Vector2 size) : base(surface, block, size)
    {
        paint = new LcdPaint(surface);
    }

    public override ScriptUpdate NeedsUpdate => ScriptUpdate.Update10;

    public override void Run()
    {
        try
        {
            base.Run();
            var view = new RectangleF((m_surface.TextureSize - m_surface.SurfaceSize) / 2, m_surface.SurfaceSize);
            var cube = m_block as MyCubeBlock;
            using (var frame = m_surface.DrawFrame())
            {
                this.paint.Frame = frame;
                if (cube?.CubeGrid == null || (cube is MyTerminalBlock tb && !tb.HasLocalPlayerAccess()))
                {
                    this.paint.Rect(view.X, view.Y, view.Width, view.Height, new Color(9, 11, 22));
                    this.paint.Text(cube?.CubeGrid == null ? "NO SHIP" : "NO ACCESS", view.Center.X, view.Center.Y - view.Height * 0.04f, view.Height * 0.08f, new Color(236, 92, 80), Align.Center, false);
                    return;
                }
                string id = m_surface.Script ?? "";
                ReactorApp.IPaint paint = this.paint;
                var panel = Panels.ById(id);
                if (panel != null) { paint = Panels.Zoom(paint, panel, view, out view); id = panel.ParentId; }
                if (id.Equals(ReactorLcd.WeaponsId, StringComparison.OrdinalIgnoreCase) || id.Equals(ReactorLcd.RailgunId, StringComparison.OrdinalIgnoreCase))
                {
                    var wd = WeaponStatus.Read(cube.CubeGrid);
                    if (id.Equals(ReactorLcd.WeaponsId, StringComparison.OrdinalIgnoreCase)) WeaponStatus.Draw(paint, wd, view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    else WeaponStatus.DrawRail(paint, wd, view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                {
                    int ck = Array.FindIndex(new[] { ReactorLcd.CkOhlId, ReactorLcd.CkOhrId, ReactorLcd.CkThrustId, ReactorLcd.CkTelemetryId, ReactorLcd.CkDockId, ReactorLcd.CkReticleId, ReactorLcd.CkBoardId, ReactorLcd.CkScannerId, ReactorLcd.CkAllId, ReactorLcd.CkColumnsId }, i => id.Equals(i, StringComparison.OrdinalIgnoreCase));
                    if (ck >= 0) { Cockpit.Draw(paint, Cockpit.Read(cube.CubeGrid, cube), ck, view.X, view.Y, view.Width, view.Height, ReactorApp.Now); return; }
                }
                {
                    int avi = id.Equals(ReactorLcd.AviFlightId, StringComparison.OrdinalIgnoreCase) ? 0 : id.Equals(ReactorLcd.AviDrivesId, StringComparison.OrdinalIgnoreCase) ? 1
                        : id.Equals(ReactorLcd.AviSensorsId, StringComparison.OrdinalIgnoreCase) ? 2 : id.Equals(ReactorLcd.AviSystemsId, StringComparison.OrdinalIgnoreCase) ? 3
                        : id.Equals(ReactorLcd.AviStripId, StringComparison.OrdinalIgnoreCase) ? 4 : -1;
                    if (avi >= 0) { Avionics.Draw(paint, Avionics.Read(cube.CubeGrid), avi, view.X, view.Y, view.Width, view.Height, ReactorApp.Now); return; }
                }
                {
                    int part = id.Equals(ReactorLcd.SvcAirId, StringComparison.OrdinalIgnoreCase) ? 1 : id.Equals(ReactorLcd.SvcListId, StringComparison.OrdinalIgnoreCase) ? 2 : id.Equals(ReactorLcd.SvcTanksId, StringComparison.OrdinalIgnoreCase) ? 3 : -1;
                    if (part > 0) { Services.DrawPart(paint, Services.Read(cube.CubeGrid), part, view.X, view.Y, view.Width, view.Height, ReactorApp.Now); return; }
                }
                if (id.Equals(ReactorLcd.ServicesId, StringComparison.OrdinalIgnoreCase))
                {
                    Services.Draw(paint, Services.Read(cube.CubeGrid), view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                if (id.Equals(ReactorLcd.FeedId, StringComparison.OrdinalIgnoreCase) || id.Equals(ReactorLcd.FeedViewId, StringComparison.OrdinalIgnoreCase))
                {
                    var fd = FeedControl.Read(cube.CubeGrid);
                    if (id.Equals(ReactorLcd.FeedId, StringComparison.OrdinalIgnoreCase)) FeedControl.Draw(paint, fd, view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    else FeedControl.DrawView(paint, fd, view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                if (id.Equals(ReactorLcd.FireId, StringComparison.OrdinalIgnoreCase) || id.Equals(ReactorLcd.ScopeId, StringComparison.OrdinalIgnoreCase))
                {
                    var fc = FireControl.Read(cube.CubeGrid);
                    if (id.Equals(ReactorLcd.FireId, StringComparison.OrdinalIgnoreCase)) FireControl.Draw(paint, fc, view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    else FireControl.DrawScope(paint, fc, view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                if (id.Equals(ReactorLcd.MasterId, StringComparison.OrdinalIgnoreCase) || id.Equals(ReactorLcd.Master2Id, StringComparison.OrdinalIgnoreCase))
                {
                    MasterControl.Draw(paint, MasterControl.Read(cube.CubeGrid), view.X, view.Y, view.Width, view.Height, ReactorApp.Now,
                        id.Equals(ReactorLcd.Master2Id, StringComparison.OrdinalIgnoreCase));
                    return;
                }
                if (id.Equals(ReactorLcd.HullId, StringComparison.OrdinalIgnoreCase))
                {
                    HullConsole.Draw(paint, HullConsole.Read(cube.CubeGrid), view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                if (id.Equals(ReactorLcd.PowerGridId, StringComparison.OrdinalIgnoreCase))
                {
                    PowerGrid.Draw(paint, PowerGrid.Read(cube.CubeGrid), view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                if (id.Equals(ReactorLcd.ReactionId, StringComparison.OrdinalIgnoreCase))
                {
                    ReactionMonitor.Draw(paint, DriveStatus.Read(cube.CubeGrid), view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                if (id.Equals(ReactorLcd.CommsId, StringComparison.OrdinalIgnoreCase))
                {
                    CommsConsole.Draw(paint, CommsConsole.Read(cube.CubeGrid), view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                if (id.Equals(ReactorLcd.DrivesId, StringComparison.OrdinalIgnoreCase))
                {
                    DriveStatus.Draw(paint, DriveStatus.Read(cube.CubeGrid), view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                bool console = id.Equals(ReactorLcd.ConsoleId, StringComparison.OrdinalIgnoreCase), power = id.Equals(ReactorLcd.ConsolePowerId, StringComparison.OrdinalIgnoreCase);
                if (console || power || id.Equals(ReactorLcd.TunnelId, StringComparison.OrdinalIgnoreCase))
                {
                    var sd = ShipConsole.Read(cube.CubeGrid, cube);
                    var fwd = ShipConsole.Forward(sd, cube);
                    if (console || power) ShipConsole.Draw(paint, sd, fwd, view.X, view.Y, view.Width, view.Height, ReactorApp.Now, power);
                    else ShipConsole.DrawTunnel(paint, sd, fwd, view.X, view.Y, view.Width, view.Height, ReactorApp.Now);
                    return;
                }
                var d = ReactorApp.Read(cube.CubeGrid);
                if (string.Equals(id, ReactorLcd.HoloId, StringComparison.OrdinalIgnoreCase))
                    ReactorHolo.Draw(paint, d, view.X, view.Y, view.Width, view.Height, ReactorApp.Now, true);
                else ReactorApp.Draw(paint, d, view.X, view.Y, view.Width, view.Height, ReactorApp.Now, true);
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("reactor LCD script failed: " + e.Message); }
    }

    private sealed class LcdPaint : ReactorApp.IPaint
    {
        private readonly IMyTextSurface surface;
        private readonly StringBuilder sb = new StringBuilder();
        private readonly Dictionary<string, float> lineHeights = new Dictionary<string, float>();
        public MySpriteDrawFrame Frame;

        public LcdPaint(IMyTextSurface surface) { this.surface = surface; }

        public void Rect(float x, float y, float w, float h, Color c)
        {
            if (w <= 0 || h <= 0 || c.A == 0) return;
            Frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", new Vector2(x + w / 2, y + h / 2), new Vector2(w, h), c));
        }

        public void Dot(float cx, float cy, float r, Color c) => Ellipse(cx, cy, r, r, c);

        public void Ellipse(float cx, float cy, float rx, float ry, Color c)
        {
            if (rx <= 0 || ry <= 0 || c.A == 0) return;
            Frame.Add(new MySprite(SpriteType.TEXTURE, "Circle", new Vector2(cx, cy), new Vector2(2 * rx, 2 * ry), c));
        }

        public void Line(float x1, float y1, float x2, float y2, float th, Color c)
        {
            float dx = x2 - x1, dy = y2 - y1, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f || c.A == 0) return;
            Frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", new Vector2((x1 + x2) / 2, (y1 + y2) / 2), new Vector2(len, th), c, null, TextAlignment.CENTER, (float)Math.Atan2(dy, dx)));
        }

        public void Tri(float cx, float cy, float w, float h, float rot, Color c)
        {
            if (w <= 0 || h <= 0 || c.A == 0) return;
            Frame.Add(new MySprite(SpriteType.TEXTURE, "Triangle", new Vector2(cx, cy), new Vector2(w, h), c, null, TextAlignment.CENTER, rot));
        }

        public void Image(string hud, string lcd, float cx, float cy, float w, float h, float rot, Color c)
        {
            if (string.IsNullOrEmpty(lcd) || w <= 0 || h <= 0 || c.A == 0) return;
            Frame.Add(new MySprite(SpriteType.TEXTURE, lcd, new Vector2(cx, cy), new Vector2(w, h), c, null, TextAlignment.CENTER, rot));
        }

        public void Text(string s, float x, float y, float px, Color c, Align a, bool mono)
        {
            string font = mono ? "Monospace" : "White";
            if (!lineHeights.TryGetValue(font, out float lh))
            {
                sb.Clear().Append("Ag");
                lh = surface.MeasureStringInPixels(sb, font, 1f).Y;
                if (lh <= 0) lh = 30;
                lineHeights[font] = lh;
            }
            var sp = MySprite.CreateText(s, font, c, px / lh, a == Align.Left ? TextAlignment.LEFT : a == Align.Center ? TextAlignment.CENTER : TextAlignment.RIGHT);
            sp.Position = new Vector2(x, y);
            Frame.Add(sp);
        }
    }
}

/// <summary>
/// Draws the Protogen screens at 1024 pixels or more on their short side. A screen's texture size comes from its block's
/// definition, and cockpit screens are often 128 or 256, which blurs small text. The bigger texture is made only while a
/// Protogen screen is chosen, and the screen goes back to its own size when another script is chosen (choosing text or
/// None doesn't select a script, so it keeps the bigger texture until a script is picked or the block is reloaded). The
/// texture grows at most 4 times and to at most 2048 pixels on its long side. Only this PC's copy of the texture changes,
/// so nothing is sent to the server.
/// </summary>
[HarmonyPatch(typeof(MyTextPanelComponent), nameof(MyTextPanelComponent.SelectScriptToDraw), typeof(string))]
internal static class LcdSharpen
{
    private const int Floor = 1024;
    private const int MaxScale = 4;
    private const int MaxSide = 2048;
    private sealed class Own { public Vector2I Size; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MyTextPanelComponent, Own> own = new();
    private static readonly AccessTools.FieldRef<MyTextPanelComponent, Vector2I> Size = AccessTools.FieldRefAccess<MyTextPanelComponent, Vector2I>("m_textureSize");
    private static readonly AccessTools.FieldRef<MyTextPanelComponent, string> Shown = AccessTools.FieldRefAccess<MyTextPanelComponent, string>("m_previousTextureID");

    private static void Prefix(MyTextPanelComponent __instance, string id)
    {
        try
        {
            var size = own.GetValue(__instance, c => new Own { Size = Size(c) }).Size;
            int low = Math.Min(size.X, size.Y), high = Math.Max(size.X, size.Y);
            if (low > 0 && low < Floor && id != null && id.StartsWith("ProtogenVirtualDisplays.", StringComparison.OrdinalIgnoreCase))
            {
                // grow to the floor on the short side, but no more than 4 times and no more than 2048 on the long side
                double f = Math.Min(Math.Min((double)Floor / low, MaxScale), (double)MaxSide / high);
                if (f > 1) size = new Vector2I((int)(size.X * f), (int)(size.Y * f));
            }
            if (Size(__instance) == size) return;
            Size(__instance) = size;
            __instance.ReleaseTexture(); // made again at the new size on the screen's next update
            // the release shows a blank texture without telling the screen, which then skips showing its own texture again
            // because the name hasn't changed: forget the name so the next update shows it
            Shown(__instance) = null;
        }
        catch (Exception e) { Plugin.Log.Throttled("couldn't sharpen an LCD screen: " + e.Message); }
    }
}

/// <summary>
/// Keeps your own ship's screens drawn at Flip and Burn speeds. The game draws an LCD only while it's near the camera
/// (MySessionComponentPanels.IsInRange: about 60-180 m by texture quality) and shows its standby picture otherwise. On SDX2
/// Flip and Burn moves a fast ship itself, and the camera and the ship's blocks are measured a frame apart: at 37 km/s
/// that's some 600 m, so every screen in the cockpit counts as out of range. For a screen on the ship (or anything joined
/// to it) whose seat you're in, while it goes faster than 100 m/s, the distance is taken from the seat instead, which moves
/// with the ship in the same frame. Other ships' screens, and slower flight, keep the game's own check. This PC only.
/// </summary>
[HarmonyPatch(typeof(Sandbox.Game.SessionComponents.MySessionComponentPanels), nameof(Sandbox.Game.SessionComponents.MySessionComponentPanels.IsInRange))]
internal static class LcdInRange
{
    private const double FastSq = 100 * 100;
    private static readonly AccessTools.FieldRef<Sandbox.Game.SessionComponents.MySessionComponentPanels, float> Mult =
        AccessTools.FieldRefAccess<Sandbox.Game.SessionComponents.MySessionComponentPanels, float>("m_maxDistanceMultiplierSquared");
    private static readonly AccessTools.FieldRef<Sandbox.Game.EntityComponents.MyMultiTextPanelComponent, Sandbox.Game.Entities.Cube.MyTerminalBlock> BlockOf =
        AccessTools.FieldRefAccess<Sandbox.Game.EntityComponents.MyMultiTextPanelComponent, Sandbox.Game.Entities.Cube.MyTerminalBlock>("m_block");

    private static void Prefix(Sandbox.Game.SessionComponents.MySessionComponentPanels __instance,
                               Sandbox.Game.Entities.Blocks.IMyTextPanelProvider panelProvider, ref float maxDistanceSquared)
    {
        try
        {
            if (!(Sandbox.Game.World.MySession.Static?.ControlledEntity?.Entity is Sandbox.Game.Entities.MyCubeBlock seat)) return;
            var seatGrid = seat.CubeGrid;
            if (seatGrid?.Physics == null || seatGrid.Physics.LinearVelocity.LengthSquared() < FastSq) return;
            var block = panelProvider as Sandbox.Game.Entities.MyCubeBlock
                        ?? (panelProvider is Sandbox.Game.EntityComponents.MyMultiTextPanelComponent m ? BlockOf(m) : null);
            var grid = block?.CubeGrid;
            if (grid == null || (grid != seatGrid && !Sandbox.Game.Entities.MyCubeGridGroups.Static.Physical.HasSameGroup(grid, seatGrid))) return;
            double d = (panelProvider.WorldPosition - seat.PositionComp.GetPosition()).LengthSquared();
            // in range from the seat: let the game's check pass whatever the camera's distance
            if (d < maxDistanceSquared * Mult(__instance)) maxDistanceSquared = float.MaxValue / 4;
        }
        catch (Exception e) { Plugin.Log.Throttled("couldn't keep an LCD screen in range: " + e.Message); }
    }
}
