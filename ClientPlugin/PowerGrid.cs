using System;
using System.Collections.Generic;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using static ProtogenVirtualDisplays.Orange;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The power distribution screen, in the orange schematic look: the reactors' load and the batteries' charge as big
/// rings, the main bus and the batteries as relays, where the power goes (drives, RCS, life support, the rest) on four
/// knobs, and the ship's picture from Damage Control with a marker on each power block. The reading is in
/// PowerGridRead.cs; this file draws only, so the preview can run it.
/// </summary>
internal static partial class PowerGrid
{
    /// <summary>A power block (or a group) to mark on the picture. Kind: 0 reactor, 1 battery, 2 solar, 3 drives.</summary>
    internal sealed class Place
    {
        public string Code = "", Label = "", Sub = "";
        public int Kind;
        public bool Hot, Lit = true;
        /// <summary>Its cells: min x, y, z, max x, y, z.</summary>
        public int[] Cells = new int[6];
    }

    internal sealed class Data
    {
        public double ReadAt = -100, ListsAt = -100;
        public string Ship = "";
        public double ReacMW, ReacMax, BatIn, BatOut, Stored, StoredMax, SolarMW, SolarMax, OtherMW, Out, OutMax;
        public int Reactors, ReactorsOn, Batteries, Solars, Drives, DrivesLit;
        /// <summary>The batteries' setting: AUTO, RECHARGE, DISCHARGE or MIXED.</summary>
        public string BatMode = "";
        /// <summary>MW drawn by the drives, RCS (other thrusters and gyros), life support and everything else.</summary>
        public readonly double[] Use = new double[4];
        public readonly List<Place> Places = new List<Place>();
        public ShipPic Pic;
        public string PicWhy = "";

        public float Load => OutMax > 0 ? (float)(Out / OutMax) : float.NaN;
        public float ReacLoad => ReacMax > 0 ? (float)(ReacMW / ReacMax) : float.NaN;
        public float Charge => StoredMax > 0 ? (float)(Stored / StoredMax) : float.NaN;
    }

    public static readonly string[] UseNames = { "DRV", "RCS", "LIFE", "SYS" };

    // ------------------------------------------------------------------ drawing

    /// <summary>The 1200 x 800 design into W x H (letterboxed).</summary>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        const float dw = 1200, dh = 800;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        Backdrop(pen, dw, dh);
        float load = d.Load, reac = d.ReacLoad, charge = d.Charge;
        bool overload = !float.IsNaN(load) && load > 0.9f, reacHot = !float.IsNaN(reac) && reac > 0.88f, batLow = !float.IsNaN(charge) && charge < 0.1f;
        bool blink = ((int)(t * 2)) % 2 == 0;

        // ---- header: a code line and the menu strip (this screen's tab lit)
        T(pen, "SYS > PWR " + (d.Ship.Length > 0 ? d.Ship.ToUpperInvariant() : "SHIP") + " >> BUS " + Pct(load) + " > REA " + Pct(reac) + " > BAT " + Pct(charge) + " > >", 120, 18, 6, OrM, Align.Left, true);
        Frame(pen, 28, 34, 1168, 52, OrM, 1.5f, new Color(40, 20, 6));
        string[] menu = { "SHIP", "POWER", "DRIVES", "CARGO", "COMMS", "SENSORS", "HELP" };
        for (int i = 0; i < menu.Length; i++) T(pen, menu[i], 44 + i * 92, 43, 9, i == 1 ? OrL : Or);

        string[] tabs = { ShipApps.Hull, null, ShipApps.Drives, ShipApps.Cargo, ShipApps.Comms, ShipApps.AviSensors, null };
        for (int i = 0; i < tabs.Length; i++) ScreenUi.Goes(pen, 38 + i * 92, 35, 88, 17, tabs[i]);

        // ---- left rail: keys for where the power goes, the sources, a lamp block and the drives
        for (int i = 0; i < 4; i++) Key(pen, 20, 94 + i * 53, 38, 0, UseNames[i], d.Use[i] > 0.0005);
        Key(pen, 20, 94 + 4 * 53, 38, 1, "BUS", d.Out > 0);
        Key(pen, 20, 94 + 5 * 53, 38, 1, "R" + Math.Max(1, d.Reactors), d.ReactorsOn > 0);
        Key(pen, 20, 94 + 6 * 53, 38, 2, "B" + Math.Max(1, d.Batteries), d.Batteries > 0);
        Key(pen, 20, 94 + 7 * 53, 38, 2, "S" + Math.Max(1, d.Solars), d.SolarMW > 0.0005);
        var lists = new Cat?[] { Cat.Drives, Cat.Rcs, Cat.Vents, null, null, Cat.Reactors, Cat.Batteries, Cat.Solar };
        for (int i = 0; i < lists.Length; i++) ScreenUi.Opens(pen, 20, 94 + i * 53, 38, 38, lists[i]);
        ScreenUi.Opens(pen, 20, 628, 38, 38, Cat.Drives);
        ScreenUi.Opens(pen, 20, 680, 38, 38, Cat.Drives);
        bool[] lamps = { d.ReactorsOn > 0, d.BatIn > 0.0005, d.BatOut > 0.0005, d.SolarMW > 0.0005, overload && blink, d.DrivesLit > 0 };
        for (int i = 0; i < 6; i++)
        {
            float lx = 22 + (i % 2) * 20, ly = 528 + (i / 2) * 22;
            Frame(pen, lx, ly, lx + 14, ly + 14, i == 4 && lamps[i] ? Red : Or, 1, lamps[i] ? (i == 4 ? Red : Or) : Bg);
        }
        Key(pen, 20, 628, 38, 1, "D" + Math.Max(1, d.Drives), d.DrivesLit > 0);
        Key(pen, 20, 680, 38, 0, d.DrivesLit + "/" + d.Drives, d.Drives > 0);

        // ---- the two rings: reactor load and battery charge
        Frame(pen, 68, 92, 452, 720, Or, 1.5f);
        RingPanel(pen, 80, 112, 440, 410, reac, d.Reactors > 0 ? "R" + d.Reactors : "R0",
            d.Reactors > 0 ? "REACTOR  " + MW(d.ReacMW) : "NO REACTOR", reacHot, reacHot && blink);
        RingPanel(pen, 80, 412, 440, 710, charge, d.Batteries > 0 ? "B" + d.Batteries : "B0",
            d.Batteries > 0 ? "BATTERY  " + (d.Stored).ToString(d.Stored >= 100 ? "0" : "0.0", C) + " MWh" : "NO BATTERIES", batLow, batLow && blink);

        // ---- the relays and where the power goes
        Frame(pen, 458, 92, 614, 720, Or, 1.5f);
        Relay(pen, 470, 140, "MAIN BUS", d.OutMax <= 0 ? "NO POWER" : overload ? "OVERLOAD" : "PRIMARY", "LOAD " + Pct(load) + "  " + MW(d.Out), overload, d.Out > 0);
        string bat = d.Batteries == 0 ? "NONE" : d.BatOut > d.BatIn + 0.0005 ? "DISCHARGING" : d.BatIn > 0.0005 ? "CHARGING" : "STANDBY";
        string batSub = d.Batteries == 0 ? "NO BACKUP" : d.BatMode == "AUTO" ? "AUTO SWITCH ON" : d.BatMode == "RECHARGE" ? "SET TO RECHARGE" : d.BatMode == "DISCHARGE" ? "SET TO DISCHARGE" : "MIXED SETTINGS";
        Relay(pen, 470, 326, "BACKUP", bat, batSub, batLow, d.Batteries > 0);
        Fill(pen, 466, 504, 608, 526, OrM); T(pen, "DISTRIBUTION", 537, 515, 11, Crm, Align.Center);
        foreach (var (cx, cy) in new[] { (466f, 504f), (608f, 504f), (466f, 526f), (608f, 526f) }) pen.Rect(cx - 2, cy - 2, 4, 4, Wh);
        double use = d.Use[0] + d.Use[1] + d.Use[2] + d.Use[3];
        int top = 0;
        for (int i = 1; i < 4; i++) if (d.Use[i] > d.Use[top]) top = i;
        for (int i = 0; i < 4; i++)
        {
            float f = use > 0 ? (float)(d.Use[i] / use) : 0;
            float kx = 494 + (i % 2) * 72, ky = 566 + (i / 2) * 92;
            Knob(pen, kx, ky, f, UseNames[i], MW(d.Use[i]), overload && i == top);
            Frame(pen, kx + 26, ky + 32, kx + 34, ky + 40, Wh, 1, d.Use[i] > 0.0005 ? Or : Bg);
        }
        Dashed(pen, 532, 604, 532, 690, Or); Dashed(pen, 604, 604, 604, 690, Or); Dashed(pen, 534, 694, 600, 694, Or);

        // ---- the ship with its power blocks
        Frame(pen, 622, 92, 1166, 720, Or, 1.5f);
        Brackets(pen, 640, 104, 1150, 708, Or);
        var placed = Ship(pen, d.Pic, 770, 112, 1020, 700);
        if (!placed.Ok) NoShip(pen, 770, 112, 1020, 700, d.PicWhy);
        else
        {
            var labels = new List<(float X, float Y, string Lab, string Sub, Color C)>();
            int n = Math.Min(d.Places.Count, d.Pic.Boxes.Count);
            for (int i = 0; i < n; i++)
            {
                var pl = d.Places[i]; var bx = d.Pic.Boxes[i];
                var b = placed.Box(bx.X, bx.Y, bx.W, bx.H);
                float cx = (b.X0 + b.X1) / 2, cy = (b.Y0 + b.Y1) / 2, s = pl.Kind == 3 ? 24 : 22;
                var c = pl.Hot ? Red : pl.Lit ? new Color(225, 90, 30) : OrD;
                Bolt(pen, cx - s / 2, cy - s / 2, s, c);
                if (labels.Count < 7) labels.Add((cx, cy, pl.Code, pl.Label + " " + pl.Sub, pl.Hot ? Red : Or));
            }
            var bd = placed.Bounds;
            Labels(pen, labels, (bd.X0 + bd.X1) / 2, Math.Min(bd.X0 - 24, 740), Math.Max(bd.X1 + 24, 1050), 130, 690);
        }

        // ---- footer tabs
        Frame(pen, 20, 746, 1168, 770, OrM, 1, new Color(36, 18, 5));
        foreach (var (fx, lab) in new[] { (28f, "MENU"), (162f, "POWER") })
        {
            Fill(pen, fx, 742, fx + 104, 772, new Color(190, 82, 22)); Fill(pen, fx + 104, 748, fx + 110, 772, new Color(190, 82, 22));
            T(pen, lab, fx + 12, 754, 10, Crm);
        }
        T(pen, "OUT " + MW(d.Out) + " OF " + MW(d.OutMax) + "   SOLAR " + MW(d.SolarMW) + (d.OtherMW > 0.0005 ? "   OTHER " + MW(d.OtherMW) : ""), 300, 758, 7, Crm, Align.Left, true);
        foreach (var fx in new[] { 998f, 1080f })
        {
            Frame(pen, fx, 756, fx + 76, 770, Gry, 1, new Color(18, 12, 8)); T(pen, "INPUT", fx + 6, 763, 7, Crm, Align.Left, true);
            pen.Line(fx + 48, 763, fx + 66, 763, 1, Crm); pen.Dot(fx + 66, 763, 1.5f, Wh);
        }
    }

    /// <summary>A ring gauge in a frame of rails, with a tag plate at the left and a bolt top right (lit when hot).</summary>
    private static void RingPanel(Pen p, float x0, float y0, float x1, float y1, float f, string tag, string lab, bool hot, bool flash)
    {
        int k = 0;
        for (float y = y0 + 34; y < y1 - 12; y += 6, k++)
        {
            float l = k % 5 == 0 ? 8 : 4;
            p.Line(x0 + 14, y, x0 + 14 + l, y, 1, OrM); p.Line(x1 - 14, y, x1 - 14 - l, y, 1, OrM);
        }
        Lines(p, Or, 1.5f, x0 + 40, y0 + 30, x0 + 14, y0 + 30, x0 + 14, y1 - 14, x0 + 40, y1 - 14);
        Lines(p, Or, 1.5f, x1 - 40, y0 + 30, x1 - 14, y0 + 30, x1 - 14, y1 - 14, x1 - 40, y1 - 14);
        float cx = (x0 + x1) / 2 + 24, cy = (y0 + y1) / 2 + 8;
        // the plate behind the ring: a slab with cut corners
        Fill(p, x0 + 100, cy - 70, cx, cy + 90, Brown);
        Fill(p, x0 + 60, cy - 30, x0 + 100, cy + 30, Brown);
        Lines(p, BrownL, 1, x0 + 60, cy - 30, x0 + 100, cy - 70, cx, cy - 70);
        Lines(p, BrownL, 1, x0 + 60, cy + 30, x0 + 120, cy + 90, cx, cy + 90);
        Fill(p, x0 + 34, cy - 13, x0 + 74, cy + 13, Teal); T(p, tag, x0 + 54, cy, 11, TealT, Align.Center);
        Donut(p, cx, cy, 88, f, lab, hot);
        Bolt(p, x1 - 54, y0 + 40, 34, flash ? Red : hot ? Mix(Red, Bg, 0.3f) : OrD);
    }
}
