using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Cube;
using VRageMath;
using IMyAirVent = SpaceEngineers.Game.ModAPI.Ingame.IMyAirVent;
using IMyLandingGear = SpaceEngineers.Game.ModAPI.Ingame.IMyLandingGear;
using IMySolarPanel = SpaceEngineers.Game.ModAPI.Ingame.IMySolarPanel;
using Ingame = Sandbox.ModAPI.Ingame;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Getting about a ship app on a virtual screen with the mouse: click a section of a console to fill the screen with that
/// panel (BACK and MAIN return), and DETAILS for the blocks behind it, each with its switches. What a screen is showing
/// is kept only while you play: its app in the seat's settings doesn't change.
/// </summary>
internal static class ShipNav
{
    // ------------------------------------------------------------------ what each screen shows

    private sealed class View
    {
        public string Base;
        /// <summary>The panels zoomed into, outermost first; none = the app itself.</summary>
        public readonly List<string> Path = new List<string>();
        public bool Detail, Menu;
        public int Tab, Page;
        /// <summary>The list a key opened, when the app's own tabs don't have it.</summary>
        public Cat? Extra;
        /// <summary>The ALL OFF press waiting to be pressed again, and until when.</summary>
        public double ConfirmUntil;
        /// <summary>The app's own lists and keys on this screen.</summary>
        public readonly ScreenUi Ui = new ScreenUi();
    }

    private static readonly Dictionary<(long Seat, int Slot), View> views = new Dictionary<(long, int), View>();
    private static readonly Stopwatch clock = Stopwatch.StartNew();
    private static double Now => clock.Elapsed.TotalSeconds;

    private static View Of(MyCockpit seat, int slot, string app)
    {
        var at = (seat?.EntityId ?? 0, slot);
        if (!views.TryGetValue(at, out var v) || !app.Equals(v.Base, StringComparison.OrdinalIgnoreCase))
        {
            if (views.Count > 64) views.Clear();
            views[at] = v = new View { Base = app.ToLowerInvariant() };
        }
        return v;
    }

    /// <summary>The app key a screen draws now, and whether it's the detail list over it.</summary>
    public static string Shown(MyCockpit seat, int slot, string app, out bool detail)
    {
        var v = Of(seat, slot, app);
        detail = v.Detail || v.Menu; // either covers the app
        return v.Path.Count > 0 ? v.Path[v.Path.Count - 1] : v.Base;
    }

    /// <summary>One step back out: the detail list, then each zoom. False if the screen shows its own app already.</summary>
    public static bool Back(MyCockpit seat, int slot, string app)
    {
        var v = Of(seat, slot, app);
        if (v.Detail || v.Menu) v.Detail = v.Menu = false;
        else if (v.Path.Count > 0) v.Path.RemoveAt(v.Path.Count - 1);
        else return false;
        v.ConfirmUntil = 0;
        return true;
    }

    private static void Home(View v) { v.Path.Clear(); v.Detail = v.Menu = false; v.ConfirmUntil = 0; }

    // ------------------------------------------------------------------ the sections of a console

    private struct Section { public string Key, Name; public float X0, Y0, X1, Y1; }

    /// <summary>The parts of a console that open on their own, on its design canvas (none: nothing to zoom into).</summary>
    private static List<Section> Sections(string key, out float dw, out float dh)
    {
        var list = new List<Section>();
        dw = dh = 0;
        if (key == ShipApps.CkAll)
        {
            // the whole console: the eight screens where Cockpit.Console places them
            dw = 1080; dh = 1390;
            void Add(string k, string name, float x, float y, float w, float h) => list.Add(new Section { Key = k, Name = name, X0 = x, Y0 = y, X1 = x + w, Y1 = y + h });
            Add(ShipApps.CkOhl, "overhead left", 20, 20, 470, 324); Add(ShipApps.CkOhr, "overhead right", 590, 20, 470, 324);
            Add(ShipApps.CkThrust, "thrust control", 30, 380, 410, 273); Add(ShipApps.CkTelemetry, "telemetry", 640, 380, 410, 273);
            Add(ShipApps.CkDock, "docking box", 50, 700, 380, 245); Add(ShipApps.CkReticle, "reticle", 650, 700, 380, 245);
            Add(ShipApps.CkBoard, "propulsion board", 30, 1000, 400, 267); Add(ShipApps.CkScanner, "scanner station", 650, 1000, 400, 285);
        }
        else if (key == ShipApps.AviStrip)
        {
            dw = 2440; dh = 840;
            string[] keys = { ShipApps.AviFlight, ShipApps.AviDrives, ShipApps.AviSensors, ShipApps.AviSystems };
            string[] names = { "flight", "drives", "sensors", "systems" };
            for (int i = 0; i < 4; i++) list.Add(new Section { Key = keys[i], Name = names[i], X0 = i * 610, Y0 = 0, X1 = i * 610 + 600, Y1 = 840 });
        }
        else
        {
            foreach (var p in Panels.All)
            {
                if (p.ParentKey != key) continue;
                dw = p.Dw; dh = p.Dh;
                list.Add(new Section { Key = p.Key, Name = p.Name, X0 = p.X0, Y0 = p.Y0, X1 = p.X1, Y1 = p.Y1 });
            }
        }
        return list;
    }

    /// <summary>
    /// Where the design canvas lies on a w x h screen, for the consoles that keep their design layout on that shape; false
    /// for a shape they lay out differently (their panels are then picked from a list).
    /// </summary>
    private static bool Map(string key, float w, float h, float dw, float dh, out float ox, out float oy, out float kx, out float ky)
    {
        kx = ky = Math.Min(w / dw, h / dh);
        ox = (w - dw * kx) / 2; oy = (h - dh * ky) / 2;
        switch (key)
        {
            // the ship console stretches to the screen
            case ShipApps.Console: case ShipApps.ConsolePower: kx = w / dw; ky = h / dh; ox = oy = 0; return w >= h * 1.6f;
            case ShipApps.Drives: return w >= h * 1.45f;
            case ShipApps.Comms: return w >= h * 1.5f;
            case ShipApps.Feed: return w > h * 1.05f;
            case ShipApps.Master: case ShipApps.Master2: return w > h * 1.15f;
            case ShipApps.Reaction: return w <= h * 1.15f;
            case ShipApps.Weapons: return w >= h * 1.3f;
            default: return true;
        }
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>The look of the app on the screen being drawn: its pages and buttons take after it.</summary>
    private static Look look = Look.Of("");

    private static float Bar(float h) => Math.Max(18, Math.Min(40, h * 0.08f));

    /// <summary>A ship app's screen: the app or the panel zoomed into, with its sections and buttons, or the detail list.</summary>
    public static void Draw(VdCanvas c, VdCanvas over, MyCockpit seat, int slot, string app, float W, float H, bool hover)
    {
        var v = Of(seat, slot, app);
        string key = Shown(seat, slot, app, out bool detail);
        look = Look.Of(key);
        if (detail) { if (v.Menu) DrawMenu(c, v, key, W, H); else DrawDetail(c, seat, v, key, W, H); return; }

        bool zoomed = v.Path.Count > 0;
        // zoomed in, the buttons get a strip of their own above the panel
        float bar = zoomed ? Bar(H) : 0, h = H - bar;
        var sections = Sections(key, out float dw, out float dh);
        float ox = 0, oy = 0, kx = 0, ky = 0;
        bool mapped = sections.Count > 0 && Map(key, W, h, dw, dh, out ox, out oy, out kx, out ky);
        if (mapped)
        {
            foreach (var s in sections)
            {
                string open = s.Key;
                c.Zones.Add(new VdCanvas.ClickZone(new RectangleF(ox + s.X0 * kx, bar + oy + s.Y0 * ky, (s.X1 - s.X0) * kx, (s.Y1 - s.Y0) * ky),
                    _ => { v.Path.Add(open); v.Tab = v.Page = 0; }, s.Name.ToUpperInvariant()));
            }
        }
        // with nothing to point at, a click on the picture does nothing: PANELS and DETAILS have buttons of their own

        // the app itself; its own keys are added after the sections, so they're pressed first
        int own = c.Zones.Count;
        c.OffsetY = bar;
        // whole consoles with their screens drawn small: a click zooms into one first
        bool small = key == ShipApps.CkAll || key == ShipApps.AviStrip;
        v.Ui.Open = small ? (Action<Cat>)null : cat => OpenDetail(v, key, cat);
        v.Ui.Go = small ? (Action<string>)null : to => { v.Path.Add(to); v.Tab = v.Page = 0; };
        v.Ui.Back = zoomed ? () => Back(seat, slot, app) : (Action)null;
        ScreenUi.Now = v.Ui;
        try { ShipApps.Draw(c, seat, key, W, h); }
        finally { ScreenUi.Now = null; c.OffsetY = 0; }

        if (zoomed)
        {
            c.Rect(0, 0, W, bar, look.Bg);
            float x = Button(c, over, 2, 2, bar - 4, "< BACK", () => Back(seat, slot, app));
            if (v.Path.Count > 1) x = Button(c, over, x + 4, 2, bar - 4, "MAIN", () => Home(v));
            float right = Button(c, over, W - 2, 2, bar - 4, "DETAILS", () => OpenDetail(v), true);
            var panel = Panels.ByKey(key);
            string name = (panel != null ? panel.Name : sections.Count > 0 ? "console" : "").ToUpperInvariant();
            Fit(over, name, (x + right) / 2, 2 + (bar - 4) * 0.16f, (bar - 4) * 0.66f, right - x - 8, look.Main, Align.Center, !look.Label);
        }
        else if (hover)
        {
            // in the first corner where they cover none of the app's own buttons: bottom right, top right, bottom left, top left
            float b = Bar(H) - 4, wide = (sections.Count > 0 ? 13 : 7) * b * 0.66f * 0.62f + b * 1.2f + 8;
            int mine = c.Zones.Count;
            bool Clear(float cx, float cy)
            {
                for (int i = own; i < mine; i++)
                {
                    var z = c.Zones[i].Rect;
                    if (z.X < cx + wide && z.X + z.Width > cx && z.Y < cy + b && z.Y + z.Height > cy) return false;
                }
                return true;
            }
            float low = H - b - 4, end = W - 4, y = low;
            if (!Clear(W - 4 - wide, low))
            {
                if (Clear(W - 4 - wide, 4)) y = 4;
                else if (Clear(4, low)) end = 4 + wide;
                else if (Clear(4, 4)) { y = 4; end = 4 + wide; }
            }
            float left = Button(c, over, end, y, b, "DETAILS", () => OpenDetail(v), true);
            if (sections.Count > 0) Button(c, over, left - 4, y, b, "PANELS", () => v.Menu = true, true);
        }
    }

    /// <summary>The panels of a console as a list, for any screen shape.</summary>
    private static void DrawMenu(VdCanvas c, View v, string key, float W, float H)
    {
        float m = look.Page(ReactorApp.Vd(c, W, H), W, H);
        var sections = Sections(key, out _, out _);
        float row = Math.Max(16, Math.Min(38, (H - 2 * m) / (sections.Count + 1.5f))), b = row - 3;
        float x = Button(c, c, m, m, b, "< BACK", () => v.Menu = false);
        Fit(c, "PANELS", W - m, m + (b - b * 0.66f) / 2, b * 0.66f, W - x - 3 * m, look.Main, Align.Right, !look.Label);
        // two columns on a screen too low for one
        int columns = (sections.Count + 1) * row + 2 * m > H ? 2 : 1, per = (sections.Count + columns - 1) / columns;
        float cw = (W - m * (columns + 1)) / columns;
        for (int i = 0; i < sections.Count; i++)
        {
            string open = sections[i].Key;
            Button(c, c, m + i / per * (cw + m), m + row * (1 + i % per), b, sections[i].Name.ToUpperInvariant(),
                () => { v.Menu = false; v.Path.Add(open); v.Tab = v.Page = 0; }, width: cw);
        }
    }

    private static void OpenDetail(View v) { v.Detail = true; v.Extra = null; v.Tab = v.Page = 0; v.ConfirmUntil = 0; }

    /// <summary>The details at one kind of block (a tab of its own in front when the app has none for it).</summary>
    private static void OpenDetail(View v, string key, Cat cat)
    {
        OpenDetail(v);
        v.Extra = cat;
        v.Tab = Math.Max(0, Array.IndexOf(Tabs(key), cat));
    }

    /// <summary>A button h high from x (or ending at x), drawn into over and pressed through c's zones. Returns its far edge.</summary>
    private static float Button(VdCanvas c, VdCanvas over, float x, float y, float h, string text, Action press, bool fromRight = false, Color? colour = null, bool lit = false, float width = 0)
    {
        float px = h * 0.66f, w = width > 0 ? width : text.Length * px * 0.62f + h * 0.6f;
        if (fromRight) x -= w;
        var ink = look.Button(ReactorApp.Vd(over, float.MaxValue, float.MaxValue), x, y, w, h, colour ?? (lit ? look.Lit : look.Main), lit);
        Fit(over, text, x + w / 2, y + (h - px) / 2, px, w - 4, ink, Align.Center);
        if (press != null) c.Zones.Add(new VdCanvas.ClickZone(new RectangleF(x, y, w, h), _ => press(), null));
        return fromRight ? x : x + w;
    }

    /// <summary>Text no wider than max (shortened when it would be).</summary>
    private static void Fit(VdCanvas c, string s, float x, float y, float px, float max, Color col, Align a, bool mono = true)
    {
        if (string.IsNullOrEmpty(s) || max < px) return;
        int room = (int)(max / (px * 0.6f));
        if (s.Length > room) s = room > 2 ? s.Substring(0, room - 2) + ".." : s.Substring(0, Math.Max(1, room));
        c.Text(s, x, y, px, col, a, mono);
    }

    // ------------------------------------------------------------------ the detail list

    private static readonly string[] CatNames =
    {
        "DAMAGED", "DRIVES", "RCS", "GYROS", "REACTORS", "BATTERIES", "SOLAR", "WATER", "OXYGEN", "HYDROGEN", "O2 GEN", "VENTS", "DOORS", "LIGHTS", "COMMS", "DOCKING",
        "CARGO", "WEAPONS", "SENSORS", "AIRLOCKS", "GRAVITY", "MEDICAL",
    };

    private static readonly Cat[] Power = { Cat.Reactors, Cat.Batteries, Cat.Solar };
    private static readonly Cat[] Propulsion = { Cat.Drives, Cat.Rcs, Cat.Gyros };
    private static readonly Cat[] Tanks = { Cat.Water, Cat.Oxygen, Cat.Hydrogen, Cat.Generators };
    private static readonly Cat[] Air = { Cat.Vents, Cat.Doors, Cat.Airlocks, Cat.Oxygen, Cat.Generators };

    /// <summary>The lists behind an app or panel, by what its key says; every one for a general screen.</summary>
    private static Cat[] Tabs(string key)
    {
        var panel = Panels.ByKey(key);
        if (panel != null)
            switch (panel.Slug)
            {
                case "watero2andcargo": return new[] { Cat.Water, Cat.Oxygen, Cat.Hydrogen, Cat.Cargo };
                case "rcs": return new[] { Cat.Rcs, Cat.Gyros };
                case "burnplan": case "attitude": return Propulsion;
                case "batterycells": case "batterycharge": case "batteryflow": return new[] { Cat.Batteries };
                case "powerhistory": case "power": case "reactorandbattery": case "mainbus": case "distribution": case "cycleandtraces": case "powertable": return Power;
                case "reactor": return new[] { Cat.Reactors, Cat.Batteries };
                case "antennasanddrives": return new[] { Cat.Comms, Cat.Drives };
                case "waterandlevels": case "levels": case "ladders": case "tankfeed": case "levelsandlog": return Tanks;
                case "cargoandweapons": return new[] { Cat.Cargo, Cat.Weapons };
                case "drivecore": case "drivefeed": case "drivelamps": case "drive1": case "drive2": case "drive3": case "drive4": case "columns": return new[] { Cat.Drives, Cat.Rcs };
                case "hardpoints": case "firecontrol": case "wireframe": case "chargeandheat": case "target": case "readouts": return new[] { Cat.Weapons };
                case "channels": case "keypad": case "terminal": case "messages": case "signals": case "compass": case "radar": case "alert": case "contactlist": return new[] { Cat.Comms, Cat.Sensors };
                case "rooms": case "doors": return Air;
                case "tankcards": case "totals": case "cards": case "trends": return new[] { Cat.Water, Cat.Oxygen, Cat.Hydrogen, Cat.Batteries };
                case "attention": case "statusdials": return new[] { Cat.Damaged, Cat.Vents, Cat.Doors, Cat.Airlocks };
                case "lamps": case "modules": case "servicelist": return new[] { Cat.Vents, Cat.Doors, Cat.Airlocks, Cat.Lights, Cat.Generators };
                case "emitters": return new[] { Cat.Comms, Cat.Sensors, Cat.Drives };
            }
        else
            switch (key)
            {
                case ShipApps.Power: case ShipApps.Reactor: case ShipApps.ReactorHolo: case ShipApps.PowerGrid: case ShipApps.Master: case ShipApps.Master2: return Power;
                case ShipApps.Fuel: return new[] { Cat.Water, Cat.Hydrogen, Cat.Drives };
                case ShipApps.Life: case ShipApps.Svc: case ShipApps.SvcAir: case ShipApps.SvcList: return Air;
                case ShipApps.SvcTanks: return Tanks;
                case ShipApps.Cargo: return new[] { Cat.Cargo };
                case ShipApps.Flight: case ShipApps.Tunnel: case ShipApps.CkThrust: case ShipApps.AviFlight: return Propulsion;
                case ShipApps.Drives: case ShipApps.Reaction: case ShipApps.Feed: case ShipApps.FeedView: case ShipApps.AviDrives: return new[] { Cat.Drives, Cat.Rcs, Cat.Water, Cat.Reactors };
                case ShipApps.Weapons: case ShipApps.Railgun: case ShipApps.Fire: case ShipApps.Scope: return new[] { Cat.Weapons, Cat.Sensors };
                case ShipApps.Comms: case ShipApps.AviSensors: return new[] { Cat.Comms, Cat.Sensors };
                case ShipApps.CkDock: case ShipApps.CkReticle: return new[] { Cat.Dock, Cat.Lights, Cat.Comms };
            }
        return new[] { Cat.Damaged, Cat.Drives, Cat.Reactors, Cat.Batteries, Cat.Water, Cat.Oxygen, Cat.Doors, Cat.Airlocks, Cat.Vents, Cat.Lights, Cat.Dock, Cat.Weapons, Cat.Cargo, Cat.Comms };
    }

    private struct Row
    {
        public MyTerminalBlock Block;
        public string Name, Value;
        public bool Warn;
        /// <summary>How full it is or how hard it works, for the bar under its row: 0-1, NaN = none.</summary>
        public float Level;
        /// <summary>The block's own second switch ("" = none): its label, whether it's lit, and what it does.</summary>
        public string Action;
        public bool ActionLit;
        public Action Do;
    }

    private static string Pct(double f) => Math.Round(f * 100).ToString(CultureInfo.InvariantCulture) + "%";
    private static string Num(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    private static bool In(Cat cat, MyCubeBlock b, HashSet<MyCubeBlock> guns)
    {
        switch (cat)
        {
            case Cat.Damaged: return !b.IsFunctional || (b.SlimBlock != null && b.SlimBlock.Integrity < b.SlimBlock.MaxIntegrity - 0.01f);
            case Cat.Drives: return b is Ingame.IMyThrust && DriveStatus.IsDrive(b);
            case Cat.Rcs: return b is Ingame.IMyThrust && !DriveStatus.IsDrive(b);
            case Cat.Gyros: return b is Ingame.IMyGyro;
            case Cat.Reactors: return b is Ingame.IMyReactor;
            case Cat.Batteries: return b is Ingame.IMyBatteryBlock;
            case Cat.Solar: return b is IMySolarPanel;
            case Cat.Water: return b is Ingame.IMyGasTank && ShipApps.GasOf(b) == "Water";
            case Cat.Oxygen: return b is Ingame.IMyGasTank && ShipApps.GasOf(b) == "Oxygen";
            case Cat.Hydrogen: return b is Ingame.IMyGasTank && ShipApps.GasOf(b) == "Hydrogen";
            case Cat.Generators: return b is Ingame.IMyGasGenerator;
            case Cat.Vents: return b is IMyAirVent;
            case Cat.Doors: return b is Ingame.IMyDoor && !ShipApps.IsAirlock(b);
            case Cat.Airlocks: return ShipApps.IsAirlock(b);
            case Cat.Lights: return b is Ingame.IMyLightingBlock;
            case Cat.Comms: return b is Ingame.IMyRadioAntenna || b is Ingame.IMyBeacon || b is Ingame.IMyLaserAntenna;
            case Cat.Dock: return b is Ingame.IMyShipConnector || b is IMyLandingGear;
            case Cat.Cargo: return b is Ingame.IMyCargoContainer;
            case Cat.Weapons: return guns.Contains(b);
            case Cat.Sensors: return b is Ingame.IMySensorBlock || b is Ingame.IMyOreDetector || b is Ingame.IMyCameraBlock;
            case Cat.Gravity: return b is SpaceEngineers.Game.ModAPI.Ingame.IMyGravityGeneratorBase;
            case Cat.Medical: return b is SpaceEngineers.Game.ModAPI.Ingame.IMyMedicalRoom || b.BlockDefinition.Id.SubtypeName.Contains("SurvivalKit");
            default: return false;
        }
    }

    private static Row Describe(MyTerminalBlock b)
    {
        var r = new Row { Block = b, Name = b.CustomName?.ToString() ?? b.DisplayNameText ?? "Block", Value = "", Action = "", Level = float.NaN };
        bool on = !(b is Ingame.IMyFunctionalBlock fb) || fb.Enabled;
        switch (b)
        {
            case Ingame.IMyThrust t:
                r.Level = t.MaxEffectiveThrust > 0 ? t.CurrentThrust / t.MaxEffectiveThrust : 0;
                r.Value = Pct(r.Level);
                break;
            case Ingame.IMyReactor re:
                r.Value = Num(re.CurrentOutput) + " MW";
                if (re.MaxOutput > 0) r.Level = re.CurrentOutput / re.MaxOutput;
                break;
            case Ingame.IMyBatteryBlock bat:
                r.Level = bat.MaxStoredPower > 0 ? bat.CurrentStoredPower / bat.MaxStoredPower : 0;
                r.Value = Pct(r.Level);
                var mode = bat.ChargeMode;
                r.Action = mode == Ingame.ChargeMode.Recharge ? "RECHARGE" : mode == Ingame.ChargeMode.Discharge ? "DISCHARGE" : "AUTO";
                r.ActionLit = mode != Ingame.ChargeMode.Auto;
                r.Do = () => bat.ChargeMode = mode == Ingame.ChargeMode.Auto ? Ingame.ChargeMode.Recharge : mode == Ingame.ChargeMode.Recharge ? Ingame.ChargeMode.Discharge : Ingame.ChargeMode.Auto;
                break;
            case Ingame.IMyGasTank tank:
                r.Value = Pct(tank.FilledRatio);
                r.Level = (float)tank.FilledRatio;
                r.Warn = tank.FilledRatio < 0.15;
                bool stock = tank.Stockpile;
                r.Action = "STOCKPILE"; r.ActionLit = stock; r.Do = () => tank.Stockpile = !stock;
                break;
            case IMyAirVent vent:
                VentRoom.Read(vent, out bool airtight, out float air);
                r.Value = airtight ? Pct(air) : "LEAK";
                r.Warn = !airtight;
                r.Level = airtight ? air : 0;
                bool out_ = vent.Depressurize;
                r.Action = out_ ? "DEPRESS" : "PRESSURE"; r.ActionLit = out_; r.Do = () => vent.Depressurize = !out_;
                break;
            case Ingame.IMyDoor door:
                var st = door.Status;
                bool shut = st == Ingame.DoorStatus.Closed || st == Ingame.DoorStatus.Closing;
                r.Value = st.ToString().ToUpperInvariant();
                r.Action = shut ? "OPEN" : "CLOSE"; r.Do = () => { if (shut) door.OpenDoor(); else door.CloseDoor(); };
                break;
            case Ingame.IMyShipConnector con:
                var s = con.Status;
                r.Value = s == Ingame.MyShipConnectorStatus.Connected ? "LOCKED" : s == Ingame.MyShipConnectorStatus.Connectable ? "IN RANGE" : "FREE";
                r.Action = s == Ingame.MyShipConnectorStatus.Connected ? "UNLOCK" : "LOCK"; r.ActionLit = s == Ingame.MyShipConnectorStatus.Connected;
                r.Do = () => { if (s == Ingame.MyShipConnectorStatus.Connected) con.Disconnect(); else con.Connect(); };
                break;
            case IMyLandingGear gear:
                bool locked = gear.IsLocked;
                r.Value = locked ? "LOCKED" : "FREE";
                r.Action = locked ? "UNLOCK" : "LOCK"; r.ActionLit = locked; r.Do = () => { if (locked) gear.Unlock(); else gear.Lock(); };
                break;
            case Ingame.IMyRadioAntenna ant:
                bool cast = ant.EnableBroadcasting;
                r.Value = Num(ant.Radius / 1000) + " km";
                r.Action = "BROADCAST"; r.ActionLit = cast; r.Do = () => ant.EnableBroadcasting = !cast;
                break;
            case Ingame.IMyCargoContainer cargo:
                var inv = cargo.GetInventory();
                if (inv != null && (double)inv.MaxVolume > 0) { r.Level = (float)((double)inv.CurrentVolume / (double)inv.MaxVolume); r.Value = Pct(r.Level); }
                break;
        }
        var slim = b.SlimBlock;
        if (!b.IsFunctional) { r.Value = "BROKEN"; r.Warn = true; }
        else if (slim != null && slim.Integrity < slim.MaxIntegrity - 0.01f) { r.Value = (r.Value + " HP " + Pct(slim.Integrity / slim.MaxIntegrity)).Trim(); r.Warn = true; }
        if (r.Value.Length == 0) r.Value = on ? "OK" : "OFF";
        if (!b.HasLocalPlayerAccess()) { r.Action = ""; r.Do = null; }
        return r;
    }

    private static List<MyTerminalBlock> Find(MyCockpit seat, Cat cat)
    {
        var found = new List<MyTerminalBlock>();
        var grid = seat.CubeGrid;
        var guns = new HashSet<MyCubeBlock>();
        if (cat == Cat.Weapons)
            foreach (var w in WeaponStatus.Read(grid).Guns)
                if (w.B != null && !w.B.Closed) guns.Add(w.B);
        // this ship and what's joined by rotors and pistons, as the apps count it
        foreach (var g in MyCubeGridGroups.Static.Mechanical.GetGroup(grid)?.Nodes.Select(n => n.NodeData) ?? new[] { grid })
            foreach (var b in g.GetFatBlocks())
                if (b is MyTerminalBlock tb && !b.Closed && In(cat, b, guns)) found.Add(tb);
        return found.OrderBy(b => b.CustomName?.ToString() ?? "", StringComparer.OrdinalIgnoreCase).ThenBy(b => b.EntityId).ToList();
    }

    private static void Switch(MyTerminalBlock b, bool on)
    {
        if (b != null && !b.Closed && b.HasLocalPlayerAccess() && b is Ingame.IMyFunctionalBlock f) f.Enabled = on;
    }

    private static void DrawDetail(VdCanvas c, MyCockpit seat, View v, string key, float W, float H)
    {
        if (seat?.CubeGrid == null) return;
        var p = ReactorApp.Vd(c, W, H);
        float m = look.Page(p, W, H);
        var tabs = Tabs(key);
        if (v.Extra is Cat extra && Array.IndexOf(tabs, extra) < 0) tabs = new[] { extra }.Concat(tabs).ToArray();
        v.Tab = Math.Max(0, Math.Min(tabs.Length - 1, v.Tab));
        var cat = tabs[v.Tab];
        var blocks = Find(seat, cat);

        float row = Math.Max(16, Math.Min(34, H / 14)), b = row - 3, px = b * 0.66f;

        // the way back
        float x = Button(c, c, m, m, b, "< BACK", () => v.Detail = false);
        if (v.Path.Count > 0) x = Button(c, c, x + 4, m, b, "MAIN", () => Home(v));
        var panel = Panels.ByKey(key);
        Fit(c, (panel != null ? panel.Name.ToUpperInvariant() + ": " : "") + CatNames[(int)cat] + " (" + blocks.Count + ")", W - m, m + (b - px) / 2, px, W - x - 3 * m, look.Main, Align.Right, !look.Label);

        // the tabs, wrapping onto more lines when they don't fit
        float tx = m, ty = m + row;
        if (tabs.Length > 1)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                string name = CatNames[(int)tabs[i]];
                float w = name.Length * px * 0.62f + b * 0.6f;
                if (tx + w > W - m && tx > m) { tx = m; ty += row; }
                int at = i;
                tx = Button(c, c, tx, ty, b, name, () => { v.Tab = at; v.Page = 0; v.ConfirmUntil = 0; }, lit: i == v.Tab) + 3;
            }
            ty += row;
        }
        look.Across(p, m, W - m, ty);
        ty += 6;

        // the blocks
        float foot = H - row - m - 4;
        int per = Math.Max(1, (int)((foot - ty) / row)), pages = Math.Max(1, (blocks.Count + per - 1) / per);
        v.Page = Math.Max(0, Math.Min(pages - 1, v.Page));
        c.Wheels.Add((new RectangleF(0, 0, W, H), up => v.Page = Math.Max(0, Math.Min(pages - 1, v.Page - up))));
        float onW = px * 3 * 0.62f + b * 0.6f, actW = Math.Min(px * 9 * 0.62f + b * 0.6f, W * 0.27f);
        float onX = W - m - 2 - onW, actX = onX - 4 - actW, valueX = actX - 6, nameW = valueX - m - 2 - Math.Min(W * 0.24f, px * 8);
        bool any = false;
        for (int i = v.Page * per; i < blocks.Count && i < (v.Page + 1) * per; i++)
        {
            Row r;
            try { r = Describe(blocks[i]); }
            catch (Exception e) { Plugin.Log.Throttled("details: " + e.Message); continue; }
            var block = r.Block;
            bool on = block is Ingame.IMyFunctionalBlock f && f.Enabled;
            float y = ty + (i - v.Page * per) * row, text = y + (b - px) / 2;
            look.Row(p, m, y - 1, W - 2 * m, row - 1, (i - v.Page * per) % 2 == 1, r.Level, r.Warn);
            Fit(c, r.Name, m + 2, text, px, nameW, on || !(block is Ingame.IMyFunctionalBlock) ? look.Text : look.Dim, Align.Left);
            Fit(c, r.Value, valueX, text, px, valueX - m - 2 - nameW, r.Warn ? look.Warn : look.Main, Align.Right);
            if (r.Action.Length > 0)
            {
                var act = r.Do;
                Button(c, c, actX, y, b, r.Action, () => Try(act), colour: r.ActionLit ? look.Act : (Color?)null, lit: r.ActionLit, width: actW);
            }
            if (block is Ingame.IMyFunctionalBlock)
            {
                any = true;
                bool access = block.HasLocalPlayerAccess();
                Button(c, c, onX, y, b, on ? "ON" : "OFF", access ? () => Try(() => Switch(block, !on)) : (Action)null,
                    colour: access && on ? (Color?)null : look.Dim, lit: on && access, width: onW);
            }
        }
        if (blocks.Count == 0) Fit(c, cat == Cat.Damaged ? "Nothing damaged" : "None aboard", W / 2, ty + row, px, W - 2 * m, look.Dim, Align.Center);

        // pages, and every block of the list at once
        float fy = H - b - m;
        look.Across(p, m, W - m, fy - 5);
        if (any)
        {
            float ax = Button(c, c, m, fy, b, "ALL ON", () => Try(() => { v.ConfirmUntil = 0; foreach (var t in blocks) Switch(t, true); }));
            // switching a whole list off takes a second press
            bool sure = Now < v.ConfirmUntil;
            Button(c, c, ax + 4, fy, b, sure ? "SURE? OFF" : "ALL OFF", () => Try(() =>
            {
                if (Now >= v.ConfirmUntil) { v.ConfirmUntil = Now + 4; return; }
                v.ConfirmUntil = 0;
                foreach (var t in blocks) Switch(t, false);
            }), colour: sure ? look.Warn : (Color?)null, lit: sure);
        }
        if (pages > 1)
        {
            float nx = Button(c, c, W - m, fy, b, ">", () => v.Page = (v.Page + 1) % pages, true);
            string label = (v.Page + 1) + "/" + pages;
            Fit(c, label, nx - 4, fy + (b - px) / 2, px, px * 6, look.Text, Align.Right);
            Button(c, c, nx - 8 - label.Length * px * 0.62f, fy, b, "<", () => v.Page = (v.Page + pages - 1) % pages, true);
        }
    }

    private static void Try(Action a)
    {
        try { a?.Invoke(); }
        catch (Exception e) { Plugin.Log.Throttled("switching a block: " + e.Message); }
    }
}
