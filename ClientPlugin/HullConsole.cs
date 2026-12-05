using System;
using System.Collections.Generic;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using static ProtogenVirtualDisplays.Orange;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The hull console, in the orange schematic look: the ship's picture from Damage Control in the middle with its
/// damage and callouts, hull integrity and reaction mass under it; drives, power, antennas and drive controls down
/// the left; power and thrust history, water and cargo, the cargo hold and the guns down the right. The reading is in
/// HullConsoleRead.cs; this file draws only, so the preview can run it.
/// </summary>
internal static partial class HullConsole
{
    internal sealed class Data
    {
        public double ReadAt = -100, SlowAt = -100;
        public string Ship = "";
        public DriveStatus.Data D = new DriveStatus.Data();
        public PowerGrid.Data P = new PowerGrid.Data();
        public readonly List<Row> Comms = new List<Row>(), Cargo = new List<Row>();
        public readonly List<Ctrl> Drives = new List<Ctrl>(), Guns = new List<Ctrl>();
        /// <summary>Per drive (first two): its code, thrust 0-1, feed ok, axis ok, damaged.</summary>
        public readonly List<(string Code, float Thr, bool Feed, bool Axis, bool Damaged, bool Lit)> DriveIds = new List<(string, float, bool, bool, bool, bool)>();
        public float CargoFill = float.NaN;
        public double CargoKg;
        public readonly History Reac = new History(28), Load = new History(28), Thr = new History(28), Charge = new History(28);
        public ShipPic Pic;
        public string PicWhy = "";
        /// <summary>Labels for the picture's Boxes, in order (the reactor and the drives).</summary>
        public readonly List<(string Lab, string Sub, bool Hot)> BoxLabels = new List<(string, string, bool)>();
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>The 1200 x 700 design into W x H (letterboxed).</summary>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        const float dw = 1200, dh = 700;
        float k = Math.Min(W / dw, H / dh);
        var pen = new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
        Backdrop(pen, dw, dh);
        var D = d.D; var P = d.P;
        bool blink = ((int)(t * 2)) % 2 == 0;
        float reac = P.ReacLoad, charge = P.Charge, load = P.Load;
        bool reacHot = !float.IsNaN(reac) && reac > 0.88f, loadHot = !float.IsNaN(load) && load > 0.9f, batLow = !float.IsNaN(charge) && charge < 0.1f;

        // ---- frame: the header codes and the side rails
        T(pen, "PROTOGEN::HULL", 48, 14, 6, Crm, Align.Left, true);
        T(pen, d.Ship.Length > 0 ? Clip(d.Ship, 30) : "--", 140, 14, 5, OrM, Align.Left, true);
        T(pen, "LEVELS", 892, 14, 6, Crm, Align.Left, true);
        T(pen, "PWR " + Pct(load) + "  THR " + Pct(D.Thr), 940, 14, 5, OrM, Align.Left, true);
        p.Rect(pen.X + 8 * k, pen.Y + 22 * k, Math.Max(1, k), (dh - 30) * k, OrM);
        p.Rect(pen.X + (dw - 9) * k, pen.Y + 22 * k, Math.Max(1, k), (dh - 30) * k, OrM);
        for (float y = 30; y < dh - 10; y += 12) { pen.Line(8, y, 12, y, 1, OrM); pen.Line(dw - 12, y, dw - 8, y, 1, OrM); }
        pen.Line(310, 18, 890, 18, 1, OrM);
        for (float x = 310; x < 890; x += 10) pen.Line(x, 18, x, 22, 1, OrM);

        // ---- left: the first two drives, power, antennas, drive controls
        for (int i = 0; i < 2; i++)
        {
            float y = 64 + i * 62;
            if (i < d.DriveIds.Count)
            {
                var dr = d.DriveIds[i];
                int lit = (int)Math.Round(MathHelper.Clamp(dr.Thr, 0, 1) * 24);
                var pat = new char[24];
                for (int j = 0; j < 24; j++) pat[j] = j < lit ? '1' : '0';
                IdRow(pen, 48, y, dr.Code, new string(pat), new[] { "THRUST::" + Pct(dr.Thr), dr.Feed ? "FEED OK" : "FEED DRY", dr.Damaged ? "DAMAGED" : dr.Axis ? "AXIS OK" : "AXIS OFF" }, 260, dr.Damaged || !dr.Axis || !dr.Feed);
            }
            else IdRow(pen, 48, y, "D" + (i + 1), "000000000000000000000000", new[] { "NO DRIVE", "", "" });
        }
        SignalBox(pen, 38, 168, 278, "REACTOR", "BATTERY", reac, charge, "MAIN BUS", reacHot, batLow, MW(P.ReacMW), (P.BatOut >= P.BatIn ? "OUT " + MW(P.BatOut) : "IN " + MW(P.BatIn)));
        Heading(pen, 48, 302, "DATA", "PANEL");
        DataRows(pen, 46, 322, 262, d.Comms);
        Heading(pen, 44, 524, "DRIVES", "::");
        CtrlRows(pen, 42, 540, 266, d.Drives);
        // a lamp block per drive the ship has (one saying none when there's none)
        for (int i = 0; i < Math.Max(1, Math.Min(2, d.Drives.Count)); i++)
            Squares(pen, 42 + i * 142, 654, i < d.Drives.Count ? Clip(d.Drives[i].Key, 3) : "D" + (i + 1), i < d.Drives.Count ? d.Drives[i].Lamps : "000000", Blue);

        // ---- middle: the ship
        Bolt(pen, 372, 128, 56, reacHot ? (blink ? Red : Mix(Red, Bg, 0.4f)) : OrD);
        Bolt(pen, 772, 128, 56, batLow || loadHot ? (blink ? Red : Mix(Red, Bg, 0.4f)) : OrD);
        Brackets(pen, 440, 30, 760, 612, Or);
        var placed = Ship(pen, d.Pic, 452, 40, 748, 604);
        if (!placed.Ok) NoShip(pen, 452, 40, 748, 604, d.PicWhy);
        else
        {
            var bd = placed.Bounds;
            var labels = new List<(float X, float Y, string Lab, string Sub, Color C)>();
            // damage first: a callout at the worst mark, with the count
            int hits = 0, worst = -1;
            for (int i = 0; i < d.Pic.Marks.Count; i++)
                if (d.Pic.Marks[i].S >= 2) { hits++; if (worst < 0 || d.Pic.Marks[i].S > d.Pic.Marks[worst].S) worst = i; }
            if (worst >= 0)
            {
                var m = d.Pic.Marks[worst]; var b = placed.Box(m.X, m.Y, m.W, m.H);
                labels.Add(((b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, "DMG " + hits, hits == 1 ? "1 BLOCK" : hits + " BLOCKS", Red));
            }
            for (int i = 0; i < d.Pic.Boxes.Count && i < d.BoxLabels.Count; i++)
            {
                var bx = d.Pic.Boxes[i]; var b = placed.Box(bx.X, bx.Y, bx.W, bx.H);
                labels.Add(((b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, d.BoxLabels[i].Lab, d.BoxLabels[i].Sub, d.BoxLabels[i].Hot ? Red : Or));
            }
            foreach (var c in d.Pic.Callouts)
            {
                if (labels.Count >= 6) break;
                var b = placed.Box(c.X, c.Y, c.W, c.H);
                labels.Add(((b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, Clip(c.Label, 12), "", Or));
            }
            Labels(pen, labels, (bd.X0 + bd.X1) / 2, Math.Max(456, bd.X0 - 18), Math.Min(744, bd.X1 + 18), 70, 590);
        }
        T(pen, "HULL " + Pct(D.Integ) + "  //  " + (d.Pic != null ? "DAMAGE CONTROL VIEW" : "NO PICTURE") + "  //  MASS " + Mass(D.Mass), 600, 622, 5, OrM, Align.Center, true);
        bool hullLow = !float.IsNaN(D.Integ) && D.Integ < 0.9f, waterLow = !float.IsNaN(D.Water) && D.Water < 0.1f;
        Progress(pen, 350, 634, 500, D.Integ, "HULL INTEGRITY", Pct(D.Integ), hullLow);
        Progress(pen, 350, 670, 500, D.Water, D.Electric ? "BATTERY" : "REACTION MASS", Pct(D.Water) + (D.WaterL > 0 ? "  " + Vol(D.WaterL) : ""), waterLow);

        // ---- right: history bars and numbers, water and cargo, the hold, the guns
        Bars(pen, 868, 48, 60, 28, d.Reac.Last(14), 0.88f); Bars(pen, 1098, 38, 64, 38, d.Load.Last(14), 0.9f);
        NumRows(pen, 935, 46, new[]
        {
            ("PWR", MW(P.Out), Pct(load)), ("REA", MW(P.ReacMW), Pct(reac)), ("BAT", MW(P.BatOut - P.BatIn), Pct(charge)),
        }, loadHot ? 0 : reacHot ? 1 : batLow ? 2 : -1);
        Bars(pen, 868, 120, 60, 22, d.Charge.Last(14)); Bars(pen, 1098, 108, 64, 34, d.Thr.Last(14));
        NumRows(pen, 935, 110, new[]
        {
            ("THR", Force(D.Force), Pct(D.Thr)), (D.Prop, D.Electric ? (D.Draw > 0.0001 ? ReactorApp.Power((float)D.Draw) : "IDLE") : D.Burn > 0 ? D.Burn.ToString("0.0", C) + " L/s" : "IDLE", Pct(D.Water)), ("DRV", D.DrivesLit + "/" + D.DriveCount, "LIT"),
        }, waterLow ? 1 : -1);
        SignalBox(pen, 882, 168, 278, D.Prop, "CARGO", D.Water, d.CargoFill, "FEED", waterLow, !float.IsNaN(d.CargoFill) && d.CargoFill > 0.95f,
            D.Burn > 0 ? D.Burn.ToString("0.0", C) + " L/s" : "IDLE", Mass(d.CargoKg));
        Heading(pen, 1158, 302, "CARGO", "PANEL", 15, true);
        DataRows(pen, 898, 322, 262, d.Cargo);
        T(pen, "::WEAPONS", 1158, 524, 15, Wh, Align.Right);
        CtrlRows(pen, 894, 540, 266, d.Guns);
        for (int i = 0; i < Math.Max(1, Math.Min(2, d.Guns.Count)); i++)
            Squares(pen, 896 + i * 140, 654, i < d.Guns.Count ? Clip(d.Guns[i].Key, 3) : "W" + (i + 1), i < d.Guns.Count ? d.Guns[i].Lamps : "000000", Blue);
    }
}
