using System;
using System.Collections.Generic;
using System.Linq;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The dense consoles split into apps of their own: each panel app is the console itself, unchanged, zoomed so that one of
/// its panels fills the screen, with everything outside that panel left out. Put them on several screens to read them.
/// </summary>
internal static class Panels
{
    internal sealed class Panel
    {
        /// <summary>The console it's part of: its virtual screen key and its LCD script id.</summary>
        public string ParentKey, ParentId;
        public string Slug, Name;
        /// <summary>The console's design canvas, and this panel's box on it.</summary>
        public float Dw, Dh, X0, Y0, X1, Y1;
        /// <summary>How much lettering under 11 px may grow (1: not at all), where the panel has room for it.</summary>
        public float Grow = 1;
        public string Key => ParentKey + "." + Slug;
        public string Id => ParentId + "." + Slug;
    }

    public static readonly List<Panel> All = Build();

    private static List<Panel> Build()
    {
        var list = new List<Panel>();
        Action<string, float, float, float, float> Of(string key, string id, float dw, float dh)
        {
            return (name, x0, y0, x1, y1) => list.Add(new Panel
            {
                ParentKey = key, ParentId = id, Name = name, Slug = new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()),
                Dw = dw, Dh = dh, X0 = x0, Y0 = y0, X1 = x1, Y1 = y1,
            });
        }

        var a = Of(ShipApps.Console, ReactorLcd.ConsoleId, 1284, 800);
        a("water, O2 and cargo", 20, 15, 702, 392); a("systems", 722, 15, 952, 392); a("RCS", 965, 15, 1262, 388);
        a("burn plan", 18, 405, 715, 782); a("battery cells", 735, 405, 1262, 782);
        a = Of(ShipApps.ConsolePower, ReactorLcd.ConsolePowerId, 1284, 800);
        a("power history", 18, 405, 715, 782);

        a = Of(ShipApps.Hull, ReactorLcd.HullId, 1200, 700);
        a("power", 28, 5, 322, 290); a("antennas and drives", 28, 290, 322, 692);
        a("water and levels", 872, 5, 1172, 290); a("cargo and weapons", 878, 290, 1172, 692); a("ship picture", 328, 12, 875, 692);

        a = Of(ShipApps.PowerGrid, ReactorLcd.PowerGridId, 1200, 800);
        a("reactor and battery", 66, 90, 455, 722); a("main bus", 458, 90, 616, 492); a("distribution", 458, 498, 616, 722);

        a = Of(ShipApps.Master, ReactorLcd.MasterId, 1400, 780);
        a("reactor", 38, 38, 683, 703); a("cycle and traces", 718, 58, 1372, 703);
        a = Of(ShipApps.Master2, ReactorLcd.Master2Id, 1400, 780);
        a("reactor", 38, 38, 683, 703);

        a = Of(ShipApps.Drives, ReactorLcd.DrivesId, 1280, 720);
        for (int i = 0; i < 4; i++) a("drive " + (i + 1), 26 + i * 310, 104, 326 + i * 310, 344);
        a("battery charge", 26, 362, 327, 508); a("battery flow", 336, 362, 636, 508);
        a("drive core", 642, 360, 1256, 628);

        a = Of(ShipApps.Reaction, ReactorLcd.ReactionId, 640, 1000);
        a("ladders", 106, 214, 536, 836); a("drive lamps", 90, 845, 550, 975);

        a = Of(ShipApps.Feed, ReactorLcd.FeedId, 1420, 780);
        a("levels", 690, 40, 900, 732); a("drive feed", 904, 100, 1394, 440); a("tank feed", 904, 455, 1394, 692);

        a = Of(ShipApps.Weapons, ReactorLcd.WeaponsId, 1280, 640);
        a("hardpoints", 16, 8, 368, 356); a("fire control", 22, 390, 348, 556); a("wireframe", 376, 26, 1262, 602);

        a = Of(ShipApps.Fire, ReactorLcd.FireId, 1400, 760);
        a("hardpoints", 34, 44, 424, 366); a("charge and heat", 438, 86, 726, 366);
        a("target", 944, 168, 1362, 604); a("ship picture", 110, 370, 902, 668);

        a = Of(ShipApps.Railgun, ReactorLcd.RailgunId, 1280, 640);
        a("readouts", 30, 466, 404, 600);

        a = Of(ShipApps.Comms, ReactorLcd.CommsId, 1280, 500);
        a("channels", 20, 6, 346, 236); a("keypad", 20, 238, 346, 474); a("terminal", 356, 6, 866, 330);
        a("messages", 872, 6, 1258, 222); a("signals", 872, 240, 1258, 440);

        a = Of(ShipApps.AviFlight, ReactorLcd.AviFlightId, 600, 840);
        a("attitude", 6, 24, 594, 428); a("compass", 6, 432, 594, 786);
        a = Of(ShipApps.AviDrives, ReactorLcd.AviDrivesId, 600, 840);
        a("columns", 6, 24, 594, 494); a("power table", 6, 498, 594, 800);
        a = Of(ShipApps.AviSensors, ReactorLcd.AviSensorsId, 600, 840);
        a("alert", 6, 24, 594, 296); a("radar", 6, 300, 594, 608); a("contact list", 6, 610, 594, 790);
        a = Of(ShipApps.AviSystems, ReactorLcd.AviSystemsId, 600, 840);
        a("power and status", 6, 24, 594, 400); a("levels and log", 6, 402, 594, 712);

        a = Of(ShipApps.CkBoard, ReactorLcd.CkBoardId, 900, 600);
        a("levels", 20, 14, 892, 188); a("keys left", 20, 192, 346, 568); a("keys right", 374, 192, 894, 568);
        a = Of(ShipApps.CkScanner, ReactorLcd.CkScannerId, 900, 640);
        a("emitters", 22, 34, 886, 246); a("systems", 480, 274, 896, 636);

        a = Of(ShipApps.Svc, ReactorLcd.ServicesId, 1700, 500);
        a("lamps", 68, 44, 172, 284); a("levels", 186, 52, 332, 262); a("trends", 56, 278, 200, 466); a("modules", 228, 274, 364, 458);
        a("service list", 398, 24, 766, 450); a("status dials", 778, 62, 934, 448); a("tank cards", 944, 62, 1112, 448);
        a("ship name", 1128, 46, 1484, 474); a("attention", 1492, 46, 1684, 472);
        a = Of(ShipApps.SvcAir, ReactorLcd.SvcAirId, 800, 600);
        a("rooms", 92, 60, 474, 570); a("doors", 486, 60, 776, 570);
        a = Of(ShipApps.SvcTanks, ReactorLcd.SvcTanksId, 800, 600);
        a("cards", 26, 58, 536, 578); a("totals", 556, 60, 776, 570);

        foreach (var p in list)
            if (p.ParentKey.StartsWith("ship.avi.", StringComparison.Ordinal) || p.ParentKey.StartsWith("ship.services", StringComparison.Ordinal) || p.Slug == "terminal"
                || p.Slug == "readouts" || p.Slug == "cycleandtraces" || p.Slug == "drivecore" || p.Slug == "drivefeed" || p.Slug == "tankfeed")
                p.Grow = 1.4f;
        return list;
    }

    public static Panel ByKey(string key) => key == null ? null : All.FirstOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
    public static Panel ById(string id) => id == null ? null : All.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>A console's name for its panels: without the colour in brackets.</summary>
    private static string Short(string name)
    {
        int at = name.IndexOf(" (", StringComparison.Ordinal);
        // the two kinds of ship console and master control keep theirs: it's what tells them apart
        return at < 0 || name.Contains("(power history)") || name.Contains("detailed") ? name : name.Substring(0, at);
    }

    /// <summary>A panel's name for the LCD script list, which cuts long names off: "and" as "/", battery as batt.</summary>
    private static string Brief(string name) => name.Replace(" and ", "/").Replace(", ", "/").Replace("battery", "batt");

    /// <summary>The app list with each console's panels right after it.</summary>
    public static (string Key, string Label, string Tip)[] WithPanels((string Key, string Label, string Tip)[] apps) =>
        apps.SelectMany(a => new[] { a }.Concat(All.Where(p => p.ParentKey == a.Key).Select(p =>
            (p.Key, Short(a.Label) + ": " + p.Name, "One panel of " + Short(a.Label) + " filling the screen: " + p.Name)))).ToArray();

    /// <summary>The LCD script list with each console's panels right after it.</summary>
    public static (string Id, string Name)[] WithPanels((string Id, string Name)[] apps) =>
        apps.SelectMany(a => new[] { a }.Concat(All.Where(p => p.ParentId == a.Id).Select(p => (p.Id, Short(a.Name) + ": " + Brief(p.Name))))).ToArray();

    /// <summary>How far a panel may be stretched one way to fill a screen of another shape (text keeps its shape).</summary>
    private const float Stretch = 1.3f;

    /// <summary>
    /// A painter that shows one panel on a screen: give the console the returned box to draw in, and what it draws inside
    /// the panel lands filling <paramref name="screen"/>. A panel of another shape than the screen is stretched up to
    /// <see cref="Stretch"/> the long way, so it fills more of the screen; only the margins that are left stay empty.
    /// </summary>
    public static ReactorApp.IPaint Zoom(ReactorApp.IPaint inner, Panel panel, RectangleF screen, out RectangleF box)
    {
        float pad = Math.Min(screen.Width, screen.Height) * 0.015f;
        float pw = panel.X1 - panel.X0, ph = panel.Y1 - panel.Y0;
        float kx = (screen.Width - 2 * pad) / pw, ky = (screen.Height - 2 * pad) / ph, k = Math.Min(kx, ky);
        float fx = Math.Min(kx / k, Stretch), fy = Math.Min(ky / k, Stretch);
        // the console is drawn at k as before; the window spreads what lands in the panel by fx, fy round its corner
        float left = screen.X + (screen.Width - pw * k * fx) / 2, top = screen.Y + (screen.Height - ph * k * fy) / 2;
        box = new RectangleF(left - panel.X0 * k, top - panel.Y0 * k, panel.Dw * k, panel.Dh * k);
        return new Window(inner, screen, box, left, top, left + pw * k, top + ph * k, panel.Grow, fx, fy);
    }

    private sealed class Window : ReactorApp.IPaint, Cockpit.IZones
    {
        public void Zone(float x, float y, float w, float h, int fn)
        {
            if (In(x + w / 2, y + h / 2)) (p as Cockpit.IZones)?.Zone(X(x), Y(y), w * fx, h * fy, fn);
        }
        public void Press(float x, float y, float w, float h, Action press)
        {
            if (In(x + w / 2, y + h / 2)) (p as Cockpit.IZones)?.Press(X(x), Y(y), w * fx, h * fy, press);
        }
        public void Wheel(float x, float y, float w, float h, Action<int> turn)
        {
            // a list may reach past the panel: the part that shows
            float x0 = Math.Max(x, l), y0 = Math.Max(y, t), x1 = Math.Min(x + w, r), y1 = Math.Min(y + h, b);
            if (x1 > x0 && y1 > y0) (p as Cockpit.IZones)?.Wheel(X(x0), Y(y0), (x1 - x0) * fx, (y1 - y0) * fy, turn);
        }
        private readonly ReactorApp.IPaint p;
        private readonly RectangleF screen, box;
        private readonly float l, t, r, b, grow, fx, fy;

        public Window(ReactorApp.IPaint p, RectangleF screen, RectangleF box, float l, float t, float r, float b, float grow, float fx = 1, float fy = 1)
        {
            this.p = p; this.screen = screen; this.box = box; this.l = l; this.t = t; this.r = r; this.b = b; this.grow = grow; this.fx = fx; this.fy = fy;
        }

        // the console's place (unstretched) to the screen's
        private float X(float x) => l + (x - l) * fx;
        private float Y(float y) => t + (y - t) * fy;
        private float F => Math.Min(fx, fy);

        private bool In(float x, float y) => x >= l && x <= r && y >= t && y <= b;

        public void Rect(float x, float y, float w, float h, Color c)
        {
            // the console's own backdrop covers the whole screen, margins too
            if (x <= box.X + 0.5f && y <= box.Y + 0.5f && x + w >= box.X + box.Width - 0.5f && y + h >= box.Y + box.Height - 0.5f)
            {
                p.Rect(screen.X, screen.Y, screen.Width, screen.Height, c);
                return;
            }
            float x0 = Math.Max(x, l), y0 = Math.Max(y, t), x1 = Math.Min(x + w, r), y1 = Math.Min(y + h, b);
            if (x1 > x0 && y1 > y0) p.Rect(X(x0), Y(y0), (x1 - x0) * fx, (y1 - y0) * fy, c);
        }

        public void Dot(float cx, float cy, float rad, Color c) { if (In(cx, cy)) p.Dot(X(cx), Y(cy), rad * F, c); }
        public void Ellipse(float cx, float cy, float rx, float ry, Color c) { if (In(cx, cy)) p.Ellipse(X(cx), Y(cy), rx * fx, ry * fy, c); }

        public void Line(float x1, float y1, float x2, float y2, float th, Color c)
        {
            // cut to the panel (Liang-Barsky)
            float dx = x2 - x1, dy = y2 - y1, from = 0, to = 1;
            bool Edge(float d, float q)
            {
                if (d == 0) return q >= 0;
                float s = q / d;
                if (d < 0) { if (s > to) return false; if (s > from) from = s; }
                else { if (s < from) return false; if (s < to) to = s; }
                return true;
            }
            if (!Edge(-dx, x1 - l) || !Edge(dx, r - x1) || !Edge(-dy, y1 - t) || !Edge(dy, b - y1)) return;
            p.Line(X(x1 + dx * from), Y(y1 + dy * from), X(x1 + dx * to), Y(y1 + dy * to), th, c);
        }

        public void Text(string s, float x, float y, float px, Color c, Align a, bool mono)
        {
            if (string.IsNullOrEmpty(s)) return;
            // a text belongs to the panel its middle is in
            float half = s.Length * px * (mono ? 0.32f : 0.27f);
            float mid = a == Align.Center ? x : a == Align.Right ? x - half : x + half;
            if (!In(mid, y + px / 2)) return;
            if (px < 11 && grow > 1)
            {
                float bigger = Math.Min(11, px * grow);
                y -= (bigger - px) / 2;
                px = bigger;
            }
            // the text keeps its shape: its place moves with the stretch (its top, so a line stays on its row)
            p.Text(s, X(x), Y(y), px, c, a, mono);
        }

        public void Tri(float cx, float cy, float w, float h, float rot, Color c) { if (In(cx, cy)) p.Tri(X(cx), Y(cy), w * fx, h * fy, rot, c); }
        public void Image(string hud, string lcd, float cx, float cy, float w, float h, float rot, Color c)
        {
            if (In(cx, cy)) p.Image(hud, lcd, X(cx), Y(cy), w * fx, h * fy, rot, c);
        }
    }
}

/// <summary>The kinds of block a screen's key can open a list of.</summary>
internal enum Cat { Damaged, Drives, Rcs, Gyros, Reactors, Batteries, Solar, Water, Oxygen, Hydrogen, Generators, Vents, Doors, Lights, Comms, Dock, Cargo, Weapons, Sensors, Airlocks, Gravity, Medical }

/// <summary>
/// What the mouse does on one virtual screen or HUD panel: how far its lists are scrolled, and what its keys open. An LCD
/// has none (Now is null): its lists stay at the top and nothing is clickable.
/// </summary>
internal sealed class ScreenUi
{
    /// <summary>The screen being drawn.</summary>
    internal static ScreenUi Now;

    public readonly CommsConsole.View Comms = new CommsConsole.View();
    /// <summary>The sensors' contacts shown: -1 all, 0 friendly, 1 neutral, 2 hostile.</summary>
    public int Filter = -1;
    /// <summary>Opens the list of those blocks, or another app on this screen, or steps back. Null where a click zooms in first.</summary>
    public Action<Cat> Open;
    public Action<string> Go;
    public Action Back;
    private readonly Dictionary<string, int> tops = new Dictionary<string, int>();

    /// <summary>A list's first row, and what a notch of the wheel does to it (null: it all fits). start: where it is until scrolled.</summary>
    public static int Top(string list, int count, int rows, int step, int start, out Action<int> turn)
    {
        turn = null;
        int last = Math.Max(0, (count - rows + step - 1) / step * step);
        start = Math.Max(0, Math.Min(last, start));
        var ui = Now;
        if (ui == null || last == 0 || rows <= 0) return start;
        int top = ui.tops.TryGetValue(list, out int at) ? Math.Max(0, Math.Min(last, at)) : start;
        turn = up =>
        {
            int to = Math.Max(0, Math.Min(last, top - up * step));
            if (to == start) ui.tops.Remove(list); else ui.tops[list] = to;
        };
        return top;
    }

    /// <summary>A list drawn in that box, scrolled by the wheel over it: its first row.</summary>
    public static int Scroll(DriveStatus.Pen p, string list, float x0, float y0, float x1, float y1, int count, int rows, int step = 1, int start = 0)
    {
        int top = Top(list, count, rows, step, start, out var turn);
        if (turn != null) (p.P as Cockpit.IZones)?.Wheel(p.X + x0 * p.K, p.Y + y0 * p.K, (x1 - x0) * p.K, (y1 - y0) * p.K, turn);
        return top;
    }

    public static void Press(DriveStatus.Pen p, float x, float y, float w, float h, Action press)
    {
        if (Now != null && y <= p.MaxY) (p.P as Cockpit.IZones)?.Press(p.X + x * p.K, p.Y + y * p.K, w * p.K, h * p.K, press);
    }

    /// <summary>A key that opens the list of the blocks it stands for.</summary>
    public static void Opens(DriveStatus.Pen p, float x, float y, float w, float h, Cat? cat)
    {
        if (cat.HasValue && Now?.Open is Action<Cat> open) Press(p, x, y, w, h, () => open(cat.Value));
    }

    /// <summary>A menu tab that shows another app on this screen.</summary>
    public static void Goes(DriveStatus.Pen p, float x, float y, float w, float h, string key)
    {
        if (key != null && Now?.Go is Action<string> go) Press(p, x, y, w, h, () => go(key));
    }
}
