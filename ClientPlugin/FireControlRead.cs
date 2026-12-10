using System;
using System.Collections.Generic;
using Sandbox.Game.Entities;
using Sandbox.ModAPI.Ingame;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Reading the fire-control console: the guns from WeaponStatus (cached there), turned into rows a second; where the
/// target lies from the main cockpit (or a seat in use, or any seat); and Damage Control's picture with the guns'
/// cells marked. Read only.
/// </summary>
internal static partial class FireControl
{
    internal static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();
    private static readonly List<Vector3I> cells = new List<Vector3I>();

    public static Data Read(MyCubeGrid grid)
    {
        if (!ships.TryGetValue(grid.EntityId, out var d))
        {
            if (ships.Count > 16) ships.Clear();
            ships[grid.EntityId] = d = new Data();
        }
        double now = Now;
        if (now - d.ReadAt < 0.5) return d;
        d.ReadAt = now;
        d.Ship = grid.DisplayName ?? "";
        var w = WeaponStatus.Read(grid);

        // the guns, railguns first then torpedoes, PDCs and the rest
        var list = new List<WeaponStatus.Wpn>(w.Guns);
        list.RemoveAll(g => g.B == null || g.B.Closed);
        int Order(int kind) => kind == 1 ? 0 : kind == 2 ? 1 : kind == 0 ? 2 : 3;
        list.Sort((a, b) => Order(a.Kind) != Order(b.Kind) ? Order(a.Kind).CompareTo(Order(b.Kind)) : string.CompareOrdinal(a.Name, b.Name));
        d.Guns.Clear(); d.Bars.Clear(); d.MarkReady.Clear();
        Array.Copy(w.Count, d.Count, 4); Array.Copy(w.ReadyCount, d.ReadyCount, 4);
        d.Ready = w.Ready; d.Tracking = w.Tracking; d.Mags = w.Mags;
        d.Loading = d.Hot = d.On = 0; d.Charging = false; d.Sel = 0;
        float heat = float.NaN; long ammo = 0, mag = 0; int firstReady = -1, focus = -1;
        foreach (var g in list)
        {
            string st = !g.Functional || g.Damaged ? "DMG" : !g.On ? "OFF" : g.Over ? "HOT" : g.Loading ? "LOAD" : g.Charging ? "CHRG" : g.Ready ? "READY" : "--";
            int tone = !g.Functional || g.Damaged || !g.On || g.Over ? 3 : g.Loading || g.Charging ? 2 : g.Ready ? 1 : 0;
            if (g == w.Focus) focus = d.Guns.Count;
            if (g.Ready && firstReady < 0) firstReady = d.Guns.Count;
            d.Guns.Add(new Gun { Name = g.Name, State = st, Kind = g.Kind, Tone = tone, Ready = g.Ready, Tracking = g.Tracking });
            if (g.On && g.Functional) d.On++;
            if (g.Loading) d.Loading++;
            if (g.Over) d.Hot++;
            if (g.Charging) d.Charging = true;
            if (!float.IsNaN(g.Heat)) heat = float.IsNaN(heat) ? g.Heat : Math.Max(heat, g.Heat);
            if (g.Known && g.Mag > 0) { ammo += g.Ammo; mag += g.Mag; }
        }
        d.Sel = focus >= 0 ? focus : firstReady >= 0 ? firstReady : 0;
        d.Heat = heat;
        d.AmmoFrac = mag > 0 ? (float)ammo / mag : float.NaN;
        // the two bars: railguns' charge, else other guns' magazines
        int rail = 0;
        foreach (var g in list)
        {
            if (d.Bars.Count >= 2) break;
            if (g.Kind != 1) continue;
            rail++;
            d.Bars.Add(("R" + rail, float.IsNaN(g.Charge) ? (g.Known && g.Mag > 0 ? (float)g.Ammo / g.Mag : float.NaN) : g.Charge, g.Over));
        }
        int n = 0;
        foreach (var g in list)
        {
            if (d.Bars.Count >= 2) break;
            if (g.Kind == 1) continue;
            n++;
            d.Bars.Add(((g.Kind == 0 ? "P" : g.Kind == 2 ? "T" : "G") + n, g.Known && g.Mag > 0 ? (float)g.Ammo / g.Mag : float.NaN, g.Over));
        }

        // the target and where it lies from the nose
        d.Target = w.Target; d.TargetDist = w.TargetDist; d.Bearing = false;
        if (w.HasPos && w.Target != null)
        {
            var seat = Seat(grid);
            var m = seat?.WorldMatrix ?? grid.WorldMatrix;
            var dir = w.TargetPos - m.Translation;
            if (dir.LengthSquared() > 1e-6)
            {
                dir.Normalize();
                double f = Vector3D.Dot(dir, m.Forward), r = Vector3D.Dot(dir, m.Right), u = Vector3D.Dot(dir, m.Up);
                double off = Math.Acos(MathHelper.Clamp(f, -1, 1)) / (Math.PI / 2), side = Math.Sqrt(r * r + u * u);
                d.Bx = side > 1e-6 ? (float)(r / side * off) : 0;
                d.By = side > 1e-6 ? (float)(-u / side * off) : 0;
                d.Az = (float)MathHelper.ToDegrees(Math.Atan2(r, f));
                d.El = (float)MathHelper.ToDegrees(Math.Asin(MathHelper.Clamp(u, -1, 1)));
                d.Bearing = true;
            }
        }

        // the picture, with the guns' cells (the first eight), for the wide strip
        cells.Clear();
        foreach (var g in list)
        {
            if (cells.Count >= 16) break;
            cells.Add(g.B.Min); cells.Add(g.B.Max);
            d.MarkReady.Add(g.Ready);
        }
        d.Pic = ShipPicRead.Get(grid, "fire", 680f / 244f, cells, out d.PicWhy);
        return d;
    }

    private static MyCubeBlock Seat(MyCubeGrid grid)
    {
        MyCubeBlock any = null, used = null;
        foreach (var b in grid.GetFatBlocks())
        {
            if (!(b is IMyShipController sc) || b.Closed) continue;
            if (sc.IsMainCockpit) return b;
            if (used == null && sc.IsUnderControl) used = b;
            if (any == null && sc.CanControlShip) any = b;
        }
        return used ?? any;
    }
}
