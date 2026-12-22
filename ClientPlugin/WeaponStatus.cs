using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Cube;
using Sandbox.Game.EntityComponents;
using Sandbox.Game.Weapons;
using Sandbox.Game.Weapons.Guns;
using VRage.Game.ModAPI;
using Sandbox.ModAPI.Ingame;
using VRage.Game;
using VRage.Game.Entity;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The weapons display and the railgun screen, after the fire-control screens in The Expanse. The weapons display lists
/// the ship's hardpoints (PDCs, railguns, torpedo launchers and any other gun) with their rounds and state, the fire
/// control (target, guns ready) and a wireframe view of each gun model aboard, drawn from the gun's own 3D model with
/// its turret where it aims (a drawn figure while the model loads); while a railgun charges, the view shows that
/// railgun. The railgun screen is that view on its own, with the gun's charge, rounds, heat and target.
/// WeaponCore guns are read from WeaponCore's own weapon objects on this PC; guns WeaponCore doesn't run (vanilla
/// turrets, gatlings, autocannons, launchers, artillery and railguns, or modded ones on the vanilla gun blocks) from the
/// game's own gun: rounds in the magazine, the railgun's capacitor, the turret's target. Read only: nothing is set,
/// aimed or fired.
/// </summary>
internal static class WeaponStatus
{
    // ------------------------------------------------------------------ reading the guns

    internal sealed class Wpn
    {
        public MyCubeBlock B;
        public string Name = "", Round = "";
        /// <summary>0 PDC, 1 railgun, 2 torpedo launcher, 3 any other gun.</summary>
        public int Kind;
        public bool Fixed, Functional, On, Known, Loading, Charging, Over, Tracking, Damaged;
        /// <summary>A gun WeaponCore doesn't run, read from the game's own gun.</summary>
        public bool Vanilla;
        public int Ammo, Mag, Mags;
        /// <summary>0-1, NaN when the gun doesn't charge (or it can't be read).</summary>
        public float Charge = float.NaN, Heat = float.NaN, Integ = 1, Draw;
        public double TargetDist = -1;
        public string Target;
        /// <summary>Where the target is (world), when HasPos.</summary>
        public Vector3D TargetPos;
        public bool HasPos;
        public float LastCharge = float.NaN;

        public bool Ready => Functional && On && !Loading && !Over && (Known ? Ammo > 0 && (float.IsNaN(Charge) || Charge >= 0.999f) : true);
    }

    internal sealed class Model
    {
        public string Name = "";
        public int Kind, Count, Ready;
        public GunWire.Pose Pose;
    }

    internal sealed class Data
    {
        public double ListsAt = -100, ReadAt = -100;
        public readonly List<Wpn> Guns = new List<Wpn>();
        public int[] Count = new int[4], ReadyCount = new int[4];
        public int Ready, Tracking, Mags;
        /// <summary>The railgun last seen charging, and when.</summary>
        public Wpn Focus;
        public double FocusAt = -100;
        /// <summary>One entry per gun model aboard (up to four, the most numerous first): a gun of that model with its
        /// parts as they are now, for the wireframe view.</summary>
        public readonly List<Model> Models = new List<Model>();
        public string Target;
        public double TargetDist = -1;
        /// <summary>The nearest target's position (world), when HasPos.</summary>
        public Vector3D TargetPos;
        public bool HasPos;
    }

    /// <summary>0 point defence (SDX2 PDCs; vanilla gatlings, interior turrets, autocannons), 1 railgun, 2 launcher
    /// (torpedoes, missiles, rockets), 3 the rest (artillery, assault cannons, modded guns).</summary>
    public static int KindOf(string sub, MyCubeBlock b = null)
    {
        bool Has(string s) => sub.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0;
        if (sub.StartsWith("sdx_pdc", StringComparison.OrdinalIgnoreCase) || Has("pdc")) return 0;
        if (Has("railgun")) return 1;
        if (Has("torpedo") || Has("missile") || Has("rocket")) return 2;
        if (Has("gatling") || Has("interior") || Has("autocannon")) return 0;
        // vanilla gun blocks by type when the subtype says nothing
        if (b is SpaceEngineers.Game.ModAPI.Ingame.IMyLargeMissileTurret || b is Sandbox.ModAPI.Ingame.IMySmallMissileLauncher) return 2;
        if (b is SpaceEngineers.Game.ModAPI.Ingame.IMyLargeGatlingTurret || b is SpaceEngineers.Game.ModAPI.Ingame.IMyLargeInteriorTurret || b is Sandbox.ModAPI.Ingame.IMySmallGatlingGun) return 0;
        return 3;
    }

    internal static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();
    private static bool failed;

    public static Data Read(MyCubeGrid grid)
    {
        if (!ships.TryGetValue(grid.EntityId, out var d))
        {
            if (ships.Count > 16) ships.Clear();
            ships[grid.EntityId] = d = new Data();
        }
        double now = Now;
        if (now - d.ListsAt > 5)
        {
            d.ListsAt = now;
            var old = d.Guns.ToDictionary(g => g.B.EntityId);
            d.Guns.Clear();
            try
            {
                foreach (var g in MyCubeGridGroups.Static.Mechanical.GetGroup(grid)?.Nodes.Select(n => n.NodeData) ?? new[] { grid })
                    foreach (var b in g.GetFatBlocks())
                    {
                        if (!(b is MyTerminalBlock)) continue;
                        // WeaponCore's guns, else the game's own (vanilla, or modded on the vanilla gun blocks)
                        bool wc = Comp(b) != null;
                        if (!wc && !(b is Sandbox.ModAPI.Ingame.IMyUserControllableGun && b is IMyGunObject<MyGunBase>)) continue;
                        if (!old.TryGetValue(b.EntityId, out var w)) w = new Wpn { B = b };
                        w.Vanilla = !wc;
                        string sub = b.BlockDefinition?.Id.SubtypeName ?? "";
                        w.Kind = KindOf(sub, b);
                        w.Fixed = w.Vanilla ? !(b is Sandbox.ModAPI.Ingame.IMyLargeTurretBase) : sub.IndexOf("Fixed", StringComparison.OrdinalIgnoreCase) >= 0 || w.Kind == 2;
                        d.Guns.Add(w);
                    }
            }
            catch (Exception e) { Plugin.Log.Throttled("weapons: block list failed: " + e.Message); }
            d.Guns.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : string.CompareOrdinal(Name(a.B), Name(b.B)));
            d.ReadAt = -100;
        }
        if (now - d.ReadAt > 0.25)
        {
            d.ReadAt = now;
            try { Sum(d, grid, now); }
            catch (Exception e) { Plugin.Log.Throttled("weapons: reading the guns failed: " + e.Message); }
        }
        return d;
    }

    private static string Name(MyCubeBlock b) => (b as MyTerminalBlock)?.CustomName?.ToString() ?? b.DisplayNameText ?? "";

    private static void Sum(Data d, MyCubeGrid grid, double now)
    {
        Array.Clear(d.Count, 0, 4); Array.Clear(d.ReadyCount, 0, 4);
        d.Ready = d.Tracking = d.Mags = 0;
        d.Target = null; d.TargetDist = -1; d.HasPos = false;
        foreach (var w in d.Guns)
        {
            var b = w.B;
            if (b == null || b.Closed) continue;
            w.Name = Name(b).ToUpperInvariant();
            w.Functional = b.IsFunctional;
            w.On = b is IMyFunctionalBlock fb ? fb.Enabled : true;
            var slim = b.SlimBlock;
            w.Integ = slim != null && slim.MaxIntegrity > 0 ? Math.Min(1, slim.Integrity / slim.MaxIntegrity) : 1;
            w.Damaged = w.Integ < 0.999f;
            w.Draw = b.Components.Get<MyResourceSinkComponent>()?.CurrentInputByType(MyResourceDistributorComponent.ElectricityId) ?? 0;
            w.Mags = 0;
            if (b.HasInventory && b.GetInventory(0) is Sandbox.Game.MyInventory inv)
                foreach (var it in inv.GetItems())
                    if (it.Content is MyObjectBuilder_AmmoMagazine) w.Mags += (int)it.Amount;
            if (w.Vanilla) ReadVanilla(w); else ReadWc(w);
            if (!float.IsNaN(w.Charge) && w.Kind == 1)
            {
                bool moving = !float.IsNaN(w.LastCharge) && Math.Abs(w.Charge - w.LastCharge) > 0.001f;
                if (w.Charging || moving) { d.Focus = w; d.FocusAt = now; }
                w.LastCharge = w.Charge;
            }
            d.Count[w.Kind]++;
            if (w.Ready) { d.Ready++; d.ReadyCount[w.Kind]++; }
            if (w.Tracking) d.Tracking++;
            d.Mags += w.Mags;
            if (w.Target != null && (d.TargetDist < 0 || (w.TargetDist >= 0 && w.TargetDist < d.TargetDist))) { d.Target = w.Target; d.TargetDist = w.TargetDist; d.TargetPos = w.TargetPos; d.HasPos = w.HasPos; }
        }
        if (d.Focus != null && (d.Focus.B.Closed || !d.Guns.Contains(d.Focus))) d.Focus = null;
        Models(d);
    }

    /// <summary>The gun models aboard: one gun of each (one tracking, if any) with its parts where they are now.</summary>
    private static void Models(Data d)
    {
        d.Models.Clear();
        var by = new Dictionary<MyDefinitionId, (Model M, Wpn Rep)>();
        foreach (var w in d.Guns)
        {
            if (w.B == null || w.B.Closed || w.B.BlockDefinition == null) continue;
            var id = w.B.BlockDefinition.Id;
            if (!by.TryGetValue(id, out var e))
                e = (new Model { Kind = w.Kind, Name = (w.B.BlockDefinition.DisplayNameText ?? id.SubtypeName).ToUpperInvariant() }, w);
            e.M.Count++;
            if (w.Ready) e.M.Ready++;
            if (w.Tracking && !e.Rep.Tracking) e.Rep = w;
            by[id] = e;
        }
        foreach (var e in by.Values.OrderByDescending(x => x.M.Count).ThenBy(x => x.M.Kind).Take(4).OrderBy(x => x.M.Kind))
        {
            e.M.Pose = GunWire.Snap(e.Rep.B);
            d.Models.Add(e.M);
        }
    }

    // WeaponCore's weapon, by reflection (its types are in a mod, not a reference): Platform.Weapons[0]
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Dictionary<KeyValuePair<Type, string>, FieldInfo> fields = new Dictionary<KeyValuePair<Type, string>, FieldInfo>();

    private static object F(object o, string name)
    {
        if (o == null) return null;
        var key = new KeyValuePair<Type, string>(o.GetType(), name);
        if (!fields.TryGetValue(key, out var fi))
        {
            for (var t = key.Key; t != null && fi == null; t = t.BaseType) fi = t.GetField(name, Any | BindingFlags.DeclaredOnly);
            fields[key] = fi;
        }
        return fi?.GetValue(o);
    }

    private static object Comp(MyCubeBlock b)
    {
        if (b?.Components == null) return null;
        foreach (var comp in b.Components)
        {
            var t = comp?.GetType();
            if (t != null && t.Name == "WeaponComponent" && t.FullName != null && t.FullName.StartsWith("CoreSystems", StringComparison.Ordinal)) return comp;
        }
        return null;
    }

    private static void ReadWc(Wpn w)
    {
        w.Known = false; w.Loading = w.Charging = w.Over = w.Tracking = false;
        w.Charge = w.Heat = float.NaN; w.Target = null; w.TargetDist = -1; w.HasPos = false;
        if (failed) return;
        try
        {
            if (!(F(F(Comp(w.B), "Platform"), "Weapons") is IList weapons) || weapons.Count == 0) return;
            var weapon = weapons[0];
            var proto = F(weapon, "ProtoWeaponAmmo");
            if (!(F(proto, "CurrentAmmo") is int rounds)) return;
            w.Known = true;
            w.Ammo = rounds;
            w.Loading = F(weapon, "Loading") is bool l && l;
            w.Charging = F(weapon, "Charging") is bool c && c;
            var cons = F(F(F(weapon, "ActiveAmmoDef"), "AmmoDef"), "Const");
            w.Mag = F(cons, "MagazineSize") is int mag ? mag : 0;
            w.Round = F(F(F(weapon, "ActiveAmmoDef"), "AmmoDef"), "AmmoRound") as string ?? "";
            if (F(weapon, "MaxCharge") is float max && max > 0)
            {
                float cur = F(proto, "CurrentCharge") is float cc ? cc : 0;
                // a gun that isn't charging or loading and has its round is full, even if this PC never sees the charge
                w.Charge = w.Charging ? MathHelper.Clamp(cur / max, 0, 1) : (!w.Loading && rounds > 0 ? 1 : MathHelper.Clamp(cur / max, 0, 1));
            }
            object part = F(weapon, "PartState"), system = F(weapon, "System");
            if (F(part, "Heat") is float heat && F(system, "MaxHeat") is int maxHeat && maxHeat > 0) w.Heat = MathHelper.Clamp(heat / maxHeat, 0, 1);
            w.Over = F(part, "Overheated") is bool o && o;
            var target = F(weapon, "Target");
            if (F(target, "HasTarget") is bool has && has)
            {
                w.Tracking = true;
                var obj = F(target, "TargetObject");
                var e = obj as MyEntity;
                // a painted or manual target, or one this PC only knows by id: the grid WeaponCore says it's on
                if (e == null && F(target, "TopEntityId") is long top && top != 0) MyEntities.TryGetEntityById(top, out e);
                if (e == null) NoteOnce("weapons: a target WeaponCore gives as " + (obj?.GetType().Name ?? "nothing") + " is shown as CONTACT");
                if (e != null && e.PositionComp != null)
                {
                    w.TargetPos = e.PositionComp.WorldVolume.Center; w.HasPos = true;
                    w.TargetDist = Vector3D.Distance(w.B.PositionComp.GetPosition(), w.TargetPos);
                    var g = e as MyCubeGrid ?? (e as MyCubeBlock)?.CubeGrid;
                    w.Target = TargetName(g ?? e, w.B);
                }
                else w.Target = "CONTACT";
            }
        }
        catch (Exception e)
        {
            failed = true;
            Plugin.Log.Throttled("weapons: WeaponCore can't be read; gun states are off until restart: " + e.Message);
        }
    }

    /// <summary>A gun WeaponCore doesn't run: rounds from its gun base, charge from its capacitor (the railgun), the
    /// target from the turret's targeting.</summary>
    private static void ReadVanilla(Wpn w)
    {
        w.Known = false; w.Loading = w.Charging = w.Over = w.Tracking = false;
        w.Charge = w.Heat = float.NaN; w.Target = null; w.TargetDist = -1; w.HasPos = false;
        try
        {
            var gb = (w.B as IMyGunObject<MyGunBase>)?.GunBase;
            if (gb != null && gb.HasAmmoMagazines)
            {
                var mag = gb.CurrentAmmoMagazineDefinition;
                w.Known = true;
                w.Ammo = gb.CurrentAmmo;
                w.Mag = mag?.Capacity ?? 0;
                w.Round = (mag?.DisplayNameText ?? "").ToUpperInvariant();
                // out of rounds in the gun with magazines in its store: it loads the next one
                w.Loading = w.Ammo == 0 && w.Mags > 0;
            }
            var cap = w.B.Components.Get<MyEntityCapacitorComponent>();
            if (cap != null && cap.Capacity > 0)
            {
                w.Charge = MathHelper.Clamp(cap.StoredPower / cap.Capacity, 0, 1);
                w.Charging = !cap.IsCharged;
            }
            if (w.B is MyLargeTurretBase turret && turret.Target is MyEntity e && e.PositionComp != null && !e.Closed)
            {
                w.Tracking = true;
                w.TargetPos = e.PositionComp.WorldVolume.Center; w.HasPos = true;
                w.TargetDist = Vector3D.Distance(w.B.PositionComp.GetPosition(), w.TargetPos);
                var g = e as MyCubeGrid ?? (e as MyCubeBlock)?.CubeGrid;
                w.Target = TargetName(g ?? e, w.B);
            }
        }
        catch (Exception ex) { Plugin.Log.Throttled("weapons: a vanilla gun can't be read: " + ex.Message); }
    }

    /// <summary>
    /// A target's name as the game's own sensors and turrets give it (MyDetectedEntityInfoHelper): the grid's name only when
    /// it's yours, your faction's or a friend's, otherwise "Large Grid" / "Small Grid" (or the character kind).
    /// </summary>
    private static string TargetName(MyEntity target, MyCubeBlock gun)
    {
        try
        {
            var name = MyDetectedEntityInfoHelper.Create(target, gun.OwnerId).Name;
            if (string.IsNullOrEmpty(name)) NoteOnce("weapons: no name for a " + target.GetType().Name + " target, shown as CONTACT");
            return string.IsNullOrEmpty(name) ? "CONTACT" : name.ToUpperInvariant();
        }
        catch (Exception ex) { NoteOnce("weapons: a target's name can't be read, shown as CONTACT: " + ex.Message); return "CONTACT"; }
    }

    private static readonly HashSet<string> noted = new HashSet<string>();

    /// <summary>Writes a line to the log the first time it comes up this game.</summary>
    private static void NoteOnce(string msg)
    {
        if (noted.Add(msg)) Plugin.Log.Write(msg);
    }

    // ------------------------------------------------------------------ drawing

    private static readonly Color Bg = new Color(6, 10, 26), C = new Color(90, 200, 245), CM = new Color(50, 120, 180), CD = new Color(22, 44, 80);
    private static readonly Color Wh = new Color(220, 235, 250), Amb = new Color(240, 170, 70), Org = new Color(235, 140, 50), Grn = new Color(80, 220, 90);
    private static readonly Color Hot = new Color(200, 240, 255), Bad = new Color(255, 100, 80), BoxFill = new Color(20, 80, 140), FillLit = new Color(40, 130, 200);

    private static readonly string[] KindShort = { "PDC", "RAIL", "TORP", "GUN" };

    private static Pen Fit(IPaint p, float x0, float y0, float W, float H, float dw, float dh) =>
        new Pen { P = p, K = Math.Min(W / dw, H / dh), X = x0 + (W - dw * Math.Min(W / dw, H / dh)) / 2, Y = y0 + (H - dh * Math.Min(W / dw, H / dh)) / 2, MaxY = dh };

    private static (string Text, Color Col) State(Wpn w)
    {
        if (!w.Functional) return ("DAMAGED", Bad);
        if (!w.On) return ("OFF", CM);
        if (w.Over) return ("OVERHEAT", Bad);
        if (w.Loading) return ("RELOAD", Amb);
        if (!float.IsNaN(w.Charge) && w.Charge < 0.999f) return ("CHARGE", Amb);
        if (w.Known && w.Ammo == 0) return (w.Mags > 0 ? "RELOAD" : "EMPTY", w.Mags > 0 ? Amb : Bad);
        if (w.Tracking) return ("TRACKING", Hot);
        return (w.Kind == 2 ? "LOADED" : "ARMED", Wh);
    }

    private static float Fill(Wpn w) => !float.IsNaN(w.Charge) && w.Kind == 1 ? w.Charge : w.Known && w.Mag > 0 ? Math.Min(1, w.Ammo / (float)w.Mag) : w.Ready ? 1 : 0;

    private static string Dist(double m) => m < 0 ? "--" : m >= 1000 ? (m / 1000).ToString(m < 100000 ? "0.0" : "0", ReactorApp.C) + " km" : m.ToString("0", ReactorApp.C) + " m";

    private static void Header(Pen pen, float x0, float x1, float y, string code, string title)
    {
        pen.Text(code, x0 + 4, y - 12, 7, CM);
        pen.Line(x0, y, x1, y, 1, CM); pen.Line(x0, y, x0 + (x1 - x0) * 0.85f, y, 1.5f, C);
        if (title != null) pen.Text(title, x0, y + 6, 12, Wh, Align.Left, false);
    }

    private static void Grid(Pen pen, float x0, float y0, float x1, float y1)
    {
        for (float x = x0; x <= x1 + 0.1f; x += (x1 - x0) / 12) pen.Line(x, y0, x, y1, 1, CD);
        for (float y = y0; y <= y1 + 0.1f; y += (y1 - y0) / 8) pen.Line(x0, y, x1, y, 1, CD);
    }

    /// <summary>The weapons display into W x H.</summary>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        bool wide = W >= H * 1.3f;
        var pen = wide ? Fit(p, x0, y0, W, H, 1280, 640) : Fit(p, x0, y0, W, H, 640, 900);
        bool rail = d.Focus != null && Now - d.FocusAt < 10;
        if (wide)
        {
            Header(pen, 30, 340, 26, "FCS-01A0044", "HARDPOINT STATUS");
            List(pen, d, 40, 56, 7);
            Uplink(pen, d, 314, 56, 300);
            for (int k = 0; k < 24; k++) pen.Line(352, 60 + k * 19, k % 4 == 0 ? 364 : 360, 60 + k * 19, 1, CM);
            pen.Line(368, 40, 368, 600, 2, CD);
            Fire(pen, d, 40, 398, 300, t);
            Header(pen, 380, 1250, 26, "FCS-03AFT65", null);
            View(pen, d, rail, 400, 40, 1250, 600, t);
        }
        else
        {
            Header(pen, 30, 610, 26, "FCS-01A0044", "HARDPOINT STATUS");
            List(pen, d, 40, 56, 6);
            Uplink(pen, d, 560, 56, 250);
            Fire(pen, d, 40, 336, 570, t);
            Header(pen, 30, 610, 480, "FCS-03AFT65", null);
            View(pen, d, rail, 40, 494, 610, 890, t);
        }
    }

    private static void List(Pen pen, Data d, float x0, float y0, int rows)
    {
        if (d.Guns.Count == 0)
        {
            pen.Text("NO WEAPONS", x0 + 110, y0 + 60, 14, CM, Align.Center, false);
            pen.Text("Guns on this ship show here", x0 + 110, y0 + 84, 8, CD, Align.Center);
            return;
        }
        int n = Math.Min(rows, d.Guns.Count);
        bool more = d.Guns.Count > rows;
        if (more) n = rows - 1;
        int top = ScreenUi.Scroll(pen, "guns", x0 - rows * 3, y0, x0 + 228, y0 + rows * 44, d.Guns.Count, n);
        for (int i = 0; i < n; i++)
        {
            var w = d.Guns[top + i];
            float y = y0 + i * 44, x = x0 - i * 3;
            var (st, sc) = State(w);
            pen.Rect(x, y, 156, 30, BoxFill);
            pen.Box(x, y, x + 156, y + 30, 1.2f, C);
            float f = Fill(w);
            if (f > 0) pen.Rect(x + 3, y + 3, 140 * f, 24, w.Kind == 1 && f < 0.999f ? new Color(60, 150, 210) : FillLit);
            string name = w.Name.Length > 17 ? w.Name.Substring(0, 17) : w.Name;
            pen.Text(name, x + 8, y + 8, 12, Wh, Align.Left, false);
            pen.Rect(x + 146, y + 9, 7, 12, w.Ready ? Wh : CM);
            pen.Line(x + 156, y + 15, x + 166, y + 15, 1, CM);
            pen.Box(x + 166, y + 2, x + 228, y + 28, 1.2f, sc == Wh || sc == Hot ? CM : sc);
            pen.Text(st, x + 197, y + 9, 10, sc, Align.Center, false);
        }
        if (more)
        {
            float y = y0 + n * 44, x = x0 - n * 3;
            pen.Box(x, y, x + 228, y + 30, 1, CM);
            pen.Text((top == 0 ? "+" + (d.Guns.Count - n) + " MORE" : (top + 1) + "-" + (top + n)) + "  //  " + d.Ready + " OF " + d.Guns.Count + " READY", x + 114, y + 9, 10, C, Align.Center, false);
        }
    }

    /// <summary>The status column: the guns tracking (blue, up) and the magazines in the feed (amber, down).</summary>
    private static void Uplink(Pen pen, Data d, float cx, float y0, float h)
    {
        pen.Text("CTRL-STATUS", cx, y0, 9, Wh, Align.Center, false);
        pen.Text(d.Tracking > 0 ? "LOCKED" : "STANDBY", cx, y0 + 12, 15, d.Tracking > 0 ? C : CM, Align.Center, false);
        pen.Rect(cx - 18, y0 + 36, 36, 6, CM);
        float top = y0 + 50, bot = y0 + h;
        float up = d.Guns.Count > 0 ? d.Tracking / (float)d.Guns.Count : 0;
        pen.Line(cx - 24, bot, cx - 8, top, 1.5f, CD);
        if (up > 0)
        {
            float yy = bot - (bot - top) * up, xx = cx - 24 + 16 * up;
            pen.Line(cx - 24, bot, xx, yy, 4, C);
            pen.Line(xx, yy, xx - 9, yy + 22, 4, C);
        }
        float feed = Math.Min(1, d.Mags / Math.Max(1f, d.Guns.Count * 4f));
        pen.Line(cx + 12, top + 6, cx + 4, bot - 8, 1.5f, CD);
        if (feed > 0)
        {
            float yy = top + 6 + (bot - top - 14) * feed, xx = cx + 12 - 8 * feed;
            pen.Line(cx + 12, top + 6, xx, yy, 3, Amb);
            pen.Line(xx, yy, xx - 8, yy - 24, 3, Amb); pen.Line(xx, yy, xx + 9, yy - 22, 3, Amb);
        }
        pen.Rect(cx - 14, bot + 10, 30, 6, feed > 0 ? Amb : CD);
        pen.Text("TGT " + d.Tracking, cx + 22, top + 4, 7, CM);
        pen.Text("MAG " + d.Mags, cx + 18, bot - 20, 7, CM);
    }

    private static void Fire(Pen pen, Data d, float x0, float y0, float w, double t)
    {
        pen.Text("FIRE CONTROL", x0, y0, 14, Wh, Align.Left, false);
        pen.Line(x0 + 110, y0 + 10, x0 + w, y0 + 10, 1, CM);
        pen.Text("TARGET ......", x0, y0 + 24, 7.5f, CM);
        pen.Text(d.Target != null ? Trim(d.Target, 18) + " - " + Dist(d.TargetDist) : "NO LOCK", x0 + 78, y0 + 24, 7.5f, d.Target != null ? Amb : CM);
        pen.Text("SOLUTION ....", x0, y0 + 38, 7.5f, CM);
        string sol = d.Guns.Count == 0 ? "--" : d.Ready + " OF " + d.Guns.Count + " READY";
        pen.Text(sol, x0 + 78, y0 + 38, 7.5f, Amb);
        pen.Text("TARGET LOCK:", x0 + w, y0 + 24, 10, Wh, Align.Right, false);
        pen.Text(d.Tracking > 0 ? "TRACKING " + d.Tracking : "NONE", x0 + w, y0 + 38, 10, d.Tracking > 0 ? Amb : CM, Align.Right, false);

        // the progress bar: the railgun's charge, else the rounds loaded across the guns
        var rg = d.Focus ?? d.Guns.FirstOrDefault(g => g.Kind == 1);
        float f; string label;
        if (rg != null && !float.IsNaN(rg.Charge)) { f = rg.Charge; label = f >= 0.999f ? "RAIL CHARGED" : "RAIL CHARGE PROGRESS"; }
        else
        {
            int a = 0, m = 0;
            foreach (var g in d.Guns) if (g.Known && g.Mag > 0) { a += Math.Min(g.Ammo, g.Mag); m += g.Mag; }
            f = m > 0 ? a / (float)m : 0; label = "ROUNDS LOADED";
        }
        float by = y0 + 72;
        pen.Box(x0, by, x0 + 170, by + 36, 1.5f, Org);
        if (f > 0) pen.Rect(x0 + 4, by + 4, 162 * f, 28, f >= 0.999f ? Grn : new Color(60, 190, 80));
        pen.Text(label, x0 + 10, by + 11, 11, Wh, Align.Left, false);
        pen.Text(((int)Math.Round(f * 100)) + "%", x0 + 170, by + 40, 8, CM, Align.Right);
        for (int k = 0; k < 3; k++)
        {
            float yy = y0 + 56 + k * 34, bx = x0 + w - 108;
            int n = d.Count[k];
            pen.Rect(bx, yy, 108, 26, n > 0 ? new Color(25, 90, 150) : new Color(14, 26, 50));
            pen.Box(bx, yy, bx + 108, yy + 26, 1, CM);
            pen.Text(KindShort[k] + "  " + d.ReadyCount[k] + "/" + n, bx + 54, yy + 7, 10, n > 0 ? Wh : CM, Align.Center, false);
        }
    }

    private static string Trim(string s, int n) => s.Length > n ? s.Substring(0, n) : s;

    /// <summary>The wireframe view: the railgun charging, or the kinds of gun aboard.</summary>
    private static void View(Pen pen, Data d, bool rail, float x0, float y0, float x1, float y1, double t)
    {
        pen.Text("FIRE-CONTROL", x0, y0 + 4, 12, Wh, Align.Left, false);
        pen.Text("EXTERIOR DATA SET_01 > TRACK/" + (d.Tracking > 0 ? "ACTIVE" : "IDLE"), x0, y0 + 20, 7, CM);
        bool any = d.Guns.Count > 0, ready = any && d.Ready == d.Guns.Count;
        pen.Text(!any ? "NO WEAPONS" : ready ? "READY" : d.Ready + " OF " + d.Guns.Count + " READY", x0, y0 + 32, 15, ready ? C : Amb, Align.Left, false);
        float gy0 = y0 + 70;
        Grid(pen, x0, gy0, x1, y1);
        if (rail && d.Focus != null)
        {
            pen.Text(Trim(d.Focus.Name, 24), x1, y0 + 4, 9, Wh, Align.Right, false);
            pen.Text("CHARGE " + ((int)Math.Round((float.IsNaN(d.Focus.Charge) ? 0 : d.Focus.Charge) * 100)) + "%", x1, y0 + 18, 9, Amb, Align.Right, false);
            Gun(pen, d.Focus, x0 + 10, gy0 + 10, x1 - x0 - 20, y1 - gy0 - 20, t);
            return;
        }
        // one figure for each gun model aboard: its own wireframe (its model, a turret as it aims), else a drawn figure
        // while the model loads or when it can't be read
        var models = d.Models;
        if (models.Count == 0) return;
        float cw = (x1 - x0) / models.Count;
        for (int i = 0; i < models.Count; i++)
        {
            var m = models[i];
            int k = m.Kind;
            float cx = x0 + cw * (i + 0.5f), base_ = y1 - 50, h = Math.Min(y1 - gy0 - 90, cw * 1.4f);
            bool lit = m.Ready > 0;
            var col = k == 2 ? (lit ? Amb : new Color(150, 100, 60)) : lit ? C : CM;
            float box = Math.Min(cw - 16, y1 - gy0 - 100);
            if (!GunWire.Draw(pen, m.Pose, cx, base_ - h * 0.5f, box, box, col, t))
            {
                if (k == 0 || k == 3) Tower(pen, cx, base_, h, Math.Min(cw * 0.28f, 70), lit);
                else if (k == 1) RailIcon(pen, cx, base_ - h * 0.5f, Math.Min(cw * 0.4f, h * 0.45f), lit);
                else Torpedo(pen, cx, base_, h, Math.Min(cw * 0.16f, 40), lit);
            }
            int chars = Math.Max(8, (int)(cw / 6.5f));
            pen.Text(Trim(m.Name, chars), cx, y1 - 42, 8, Wh, Align.Center);
            pen.Text(KindShort[k] + " x" + m.Count + "  " + m.Ready + " READY", cx, y1 - 28, 8, k == 2 ? Amb : C, Align.Center);
        }
    }

    private static void Tower(Pen pen, float cx, float base_, float h, float w, bool lit)
    {
        var c = lit ? C : CM;
        Ell(pen, cx, base_, w, 7, c, 1.5f);
        Ell(pen, cx, base_ - 16, w * 0.78f, 6, c, 1.5f);
        pen.Line(cx - w, base_, cx - w, base_ + 10, 1.5f, c); pen.Line(cx + w, base_, cx + w, base_ + 10, 1.5f, c);
        float top = base_ - h;
        Poly(pen, c, 1.5f, (cx - w * 0.6f, base_ - 18), (cx - w * 0.22f, top + 40), (cx + w * 0.22f, top + 40), (cx + w * 0.6f, base_ - 18));
        foreach (var bx in new[] { -w * 0.17f, w * 0.06f })
        {
            float x = cx + bx;
            Poly(pen, c, 1.2f, (x, top + 42), (x + 3, top), (x + 11, top), (x + 12, top + 42));
            for (int k = 0; k < 10; k++) pen.Line(x + 3, top + 6 + k * 3.6f, x + 10, top + 6 + k * 3.6f, 0.8f, c);
        }
        Poly(pen, Org, 1.2f, (cx - 6, base_ - 30), (cx - 4, top + 60), (cx + 4, top + 60), (cx + 6, base_ - 30));
    }

    private static void RailIcon(Pen pen, float cx, float cy, float r, bool lit)
    {
        var c = lit ? C : CM;
        Ell(pen, cx, cy, r * 0.84f, r, c, 2.5f);
        Poly(pen, c, 1.5f, (cx - r * 0.54f, cy + r * 0.72f), (cx - r * 0.6f, cy - r * 0.36f), (cx + r * 0.43f, cy - r * 0.54f), (cx + r * 0.56f, cy + r * 0.63f));
        foreach (var dx in new[] { -r * 0.09f, r * 0.17f })
        {
            Poly(pen, c, 1.2f, (cx + dx, cy - r * 0.36f), (cx + dx + r * 0.54f, cy - r * 1.36f), (cx + dx + r * 0.7f, cy - r * 1.3f), (cx + dx + r * 0.15f, cy - r * 0.3f));
        }
        Poly(pen, Org, 1.5f, (cx - r * 0.24f, cy - r * 0.27f), (cx + r * 0.09f, cy - r * 0.47f), (cx + r * 0.33f, cy - r * 0.18f), (cx + r * 0.11f, cy + r * 0.04f), (cx - r * 0.17f, cy));
    }

    private static void Torpedo(Pen pen, float cx, float base_, float h, float w, bool lit)
    {
        var c = lit ? Amb : new Color(150, 100, 60);
        float top = base_ - h;
        Poly(pen, c, 2, (cx - w * 0.5f, top), (cx + w * 0.4f, top + 2), (cx + w * 0.75f, top + h * 0.55f), (cx + w * 0.95f, top + h * 0.85f),
            (cx + w * 0.5f, base_), (cx - w * 0.2f, base_ - h * 0.03f), (cx - w * 0.75f, top + h * 0.8f), (cx - w, top + h * 0.45f));
        pen.Line(cx - w * 0.5f, top, cx - w * 0.75f, top + h * 0.8f, 1, c);
        pen.Line(cx + w * 0.4f, top + 2, cx - w * 0.2f, base_ - h * 0.03f, 1, c);
    }

    private static void Poly(Pen pen, Color c, float w, params (float X, float Y)[] pts)
    {
        for (int i = 0; i < pts.Length; i++)
        {
            var a = pts[i]; var b = pts[(i + 1) % pts.Length];
            pen.Line(a.X, a.Y, b.X, b.Y, w, c);
        }
    }

    private static void Ell(Pen pen, float cx, float cy, float rx, float ry, Color c, float w, int n = 24)
    {
        for (int i = 0; i < n; i++)
        {
            double a = 2 * Math.PI * i / n, b = 2 * Math.PI * (i + 1) / n;
            pen.Line(cx + rx * (float)Math.Cos(a), cy + ry * (float)Math.Sin(a), cx + rx * (float)Math.Cos(b), cy + ry * (float)Math.Sin(b), w, c);
        }
    }

    /// <summary>
    /// The railgun hologram in a box: stacked coil rings at the breech and two long rails, at 3/4 view. The rings light
    /// back to front and a pulse runs up the rails as it charges; charged, it all glows and the muzzle flares.
    /// </summary>
    private static void Gun(Pen pen, Wpn w, float bx, float by, float bw, float bh, double t)
    {
        float charge = float.IsNaN(w.Charge) ? (w.Ready ? 1 : 0) : w.Charge;
        bool full = charge >= 0.999f && w.Functional && w.On;
        float q = Math.Min(bw / 960, bh / 420);
        float ux = (float)Math.Cos(MathHelper.ToRadians(-8)), uy = (float)Math.Sin(MathHelper.ToRadians(-8));
        float px = -uy, py = ux;
        float ax = bx + bw / 2 - 335 * q * ux, ay = by + bh / 2 - 335 * q * uy;
        (float X, float Y) At(float u, float v) => (ax + (ux * u + px * v) * q, ay + (uy * u + py * v) * q);
        void L((float X, float Y) a, (float X, float Y) b, float th, Color c) => pen.Line(a.X, a.Y, b.X, b.Y, th, c);

        // breech rings
        var rings = new (float U, float R, int Teeth)[] { (-60, 140, 0), (-20, 136, 16), (20, 120, 0), (55, 112, 16), (90, 98, 0), (120, 92, 16), (150, 84, 0) };
        for (int i = 0; i < rings.Length; i++)
        {
            var (u, r, teeth) = rings[i];
            bool on = i < charge * rings.Length;
            var c = full ? Hot : on ? C : CM;
            float rx = r * 0.32f;
            const int n = 24;
            for (int k = 0; k < n; k++)
            {
                double a0 = 2 * Math.PI * k / n, a1 = 2 * Math.PI * (k + 1) / n;
                L(At(u + rx * (float)Math.Cos(a0), r * (float)Math.Sin(a0)), At(u + rx * (float)Math.Cos(a1), r * (float)Math.Sin(a1)), on ? 2 * q : 1.2f * q, c);
            }
            for (int k = 0; k < teeth; k++)
            {
                double a = 2 * Math.PI * k / teeth;
                float cx = (float)Math.Cos(a), sy = (float)Math.Sin(a);
                L(At(u + rx * cx, r * sy), At(u + rx * 1.12f * cx, r * 1.12f * sy), 2 * q, c);
            }
        }
        foreach (var v in new[] { -1f, 1f })
            foreach (var frac in new[] { 1f, 0.55f })
                for (int i = 1; i < rings.Length; i++)
                    L(At(rings[i - 1].U, v * rings[i - 1].R * frac), At(rings[i].U, v * rings[i].R * frac), q, CM);

        // the rails
        const float len = 780, gap = 14, root = 150;
        foreach (var v in new[] { -1f, 1f })
        {
            var slab = new[] { At(root, v * 84), At(root + 160, v * 92), At(len, v * 60), At(len + 20, v * 40), At(len + 20, v * gap), At(root, v * gap) };
            for (int i = 0; i < slab.Length; i++) L(slab[i], slab[(i + 1) % slab.Length], 1.6f * q, full ? Hot : C);
            for (int k = 0; k < 6; k++) { float u = root + 120 + k * 100; L(At(u, v * gap), At(u, v * 64), q, CD); }
            const int segs = 26;
            for (int k = 0; k < segs; k++)
            {
                float u0 = root + 20 + k * (len - root) / segs, u1 = u0 + (len - root) / segs * 0.6f;
                bool lit = k / (float)segs < charge;
                bool pulse = lit && !full && Math.Abs(k / (float)segs - charge) < 0.06f;
                L(At(u0, v * (gap + 4)), At(u1, v * (gap + 4)), (lit ? 3 : 1.5f) * q, pulse || (lit && full) ? Hot : lit ? C : CD);
            }
        }
        // the round in the bore
        if (w.Known ? w.Ammo > 0 : true) L(At(160, 0), At(210, 0), 9 * q, Amb);
        for (float k = 0; k < len - 160; k += 16) L(At(220 + k, 0), At(226 + k, 0), q, CD);
        if (full)
        {
            var m = At(len + 30, 0);
            float b = 0.5f + 0.5f * (float)Math.Sin(t * 2.5);
            pen.Dot(m.X, m.Y, (14 + 8 * b) * q, new Color(200, 240, 255, (int)(90 + 80 * b)));
            for (int k = 0; k < 10; k++) { float u = len + 40 + k * 26; L(At(u, -3), At(u, 3), q, C); }
        }
        if (!w.Functional || !w.On)
        {
            var mid = At(335, -200);
            pen.Text(!w.Functional ? "DAMAGED" : "OFFLINE", mid.X, mid.Y, 18, !w.Functional ? Bad : CM, Align.Center, false);
        }
    }

    /// <summary>The railgun screen: the railgun last charging (else the first), its hologram, charge and readouts.</summary>
    public static void DrawRail(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        var pen = Fit(p, x0, y0, W, H, 1280, 640);
        var w = d.Focus ?? d.Guns.FirstOrDefault(g => g.Kind == 1);
        int n = d.Count[1], idx = w != null ? d.Guns.Where(g => g.Kind == 1).ToList().IndexOf(w) + 1 : 0;
        pen.Text("WPN-RAIL-" + idx.ToString("00") + (n > 1 ? "  //  " + idx + " OF " + n : ""), 30, 18, 8, CM);
        pen.Line(30, 32, 1250, 32, 1, CM); pen.Line(30, 32, 700, 32, 2, C);
        Grid(pen, 0, 70, 1280, 600);
        if (w == null)
        {
            pen.Text("NO RAILGUN", 640, 300, 28, CM, Align.Center, false);
            pen.Text("A railgun on this ship shows here", 640, 340, 10, CD, Align.Center);
            return;
        }
        float charge = float.IsNaN(w.Charge) ? (w.Ready ? 1 : 0) : w.Charge;
        bool full = charge >= 0.999f;
        var (st, sc) = State(w);
        pen.Text(Trim(w.Name, 22), 30, 40, 20, Wh, Align.Left, false);
        string state = !w.Functional || !w.On || w.Over || w.Loading ? st : full ? "READY TO FIRE" : "CHARGING";
        pen.Text(state, 330, 46, 14, full && st != "DAMAGED" && st != "OFF" ? Hot : sc == Wh ? Amb : sc, Align.Left, false);
        float bx0 = 760, bx1 = 1250, by = 44;
        pen.Rect(bx0, by, bx1 - bx0, 18, Bg);
        pen.Box(bx0, by, bx1, by + 18, 1, CM);
        for (int k = 0; k < 40; k++)
            if (k / 40f < charge) pen.Rect(bx0 + 3 + k * (bx1 - bx0 - 6) / 40, by + 3, (bx1 - bx0) / 40 - 4, 12, full ? Hot : C);
        pen.Text("CHARGE " + ((int)Math.Round(charge * 100)).ToString().PadLeft(3) + "%", bx0 - 10, by + 3, 11, Wh, Align.Right, false);

        Gun(pen, w, 90, 80, 1160, 380, t);

        var rows = new (string K, string V, bool Amber)[]
        {
            ("ROUND", w.Known ? (w.Ammo > 0 ? "LOADED  " + w.Ammo + (w.Mag > 1 ? "/" + w.Mag : "") : "NONE") + "  //  " + w.Mags + " IN STORE" : w.Mags + " IN STORE", false),
            ("DRAW", ReactorApp.Power(w.Draw), false),
            ("HEAT", float.IsNaN(w.Heat) ? "--" : ((int)Math.Round(w.Heat * 100)) + "%" + (w.Over ? "  OVERHEATED" : ""), w.Over),
            ("MOUNT", w.Fixed ? "FIXED  //  FIRES FORWARD" : "TURRET", false),
            ("TARGET", w.Target != null ? Trim(w.Target, 18) + "  //  " + Dist(w.TargetDist) : "NO LOCK", true),
            ("SOLUTION", w.Tracking ? (w.Ready ? "TRACKING  //  READY" : "TRACKING") : "--", true),
        };
        for (int i = 0; i < rows.Length; i++)
        {
            float y = 470 + i * 22;
            pen.Text(rows[i].K, 40, y, 9, CM);
            pen.Text(rows[i].V, 140, y, 9, rows[i].Amber ? Amb : C);
            pen.Line(40, y + 16, 400, y + 16, 1, CD);
        }
        pen.Text("CONDITION", 1250, 470, 11, Wh, Align.Right, false);
        var bars = new (string N, float V, Color Col)[] { ("INTEGRITY", w.Integ, w.Integ < 0.999f ? Amb : C), ("HEAT", float.IsNaN(w.Heat) ? 0 : w.Heat, w.Over ? Bad : (w.Heat > 0.8f ? Amb : C)) };
        for (int i = 0; i < bars.Length; i++)
        {
            float y = 494 + i * 26;
            pen.Text(bars[i].N, 1040, y, 9, CM, Align.Right);
            pen.Box(1050, y, 1250, y + 12, 1, CM);
            if (bars[i].V > 0) pen.Rect(1052, y + 2, 196 * MathHelper.Clamp(bars[i].V, 0, 1), 8, bars[i].Col);
        }
        pen.Text(n > 1 ? "SHOWS THE LAST RAILGUN CHARGING" : w.Tracking ? "TARGET IN TRACK" : "NO TARGET", 1250, 552, 11, C, Align.Right, false);
    }
}
