using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Sandbox.Game.World;
using Sandbox.Graphics;
using Sandbox.Graphics.GUI;
using VRage.Input;
using VRage.Utils;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The settings window's HUD tab: the HUD panels, apart from the seats' virtual screens. A preview of your display on the
/// left (drag a panel to move it, its corner or the wheel to resize it, arrows to nudge) with each panel's on / off switch
/// under it; on the right the HUD switch and background, the profiles, the picked panel, and adding a panel or copying a
/// seat's desk over.
/// </summary>
internal sealed partial class VdSettingsScreen
{
    private const int HudPage = 2;
    /// <summary>The HUD panel picked in the preview.</summary>
    private static int hudSel;
    private Vector4? hudPreview;
    private List<HudPanel> hudWork;
    private Dictionary<string, string> hudNames;
    private bool hudDragging, hudResizing;
    private float hudGrabX, hudGrabY;
    /// <summary>The display's box in screen pixels, from the last frame drawn, and the display's width over height.</summary>
    private RectangleF hudBoxPx;
    private float hudAspect = 16f / 9;
    private MyGuiControlTextbox profileName;
    /// <summary>The panels and the edges over them, drawn after the apps.</summary>
    private readonly VdCanvas canvasTop = new VdCanvas();
    /// <summary>The other plugins' areas as last drawn, for picking one with the mouse.</summary>
    private List<VRage.MyTuple<string, string, Vector4, bool, string, bool>> hudOthers;
    /// <summary>Another plugin's area picked in the preview (owner, name), and its place while it's dragged or resized.</summary>
    private static (string Owner, string Name)? extSel;
    private bool extDragging, extResizing;
    private Vector4 extRect;

    /// <summary>
    /// The HUD tab's preview: the left column's full width (a little wider on this tab), and as tall as the window's
    /// free space below it allows (it's the whole display, so it gets the room the desk's sketch doesn't need).
    /// </summary>
    private const float HudControlW = LeftControlW + 0.02f, HudPreviewW = LeftControlX + HudControlW - LeftLabelX, HudPreviewH = 0.41f;

    private void HudPageControls(float top)
    {
        var s = VdConfig.Current;
        var seat = Target(out _);
        hudWork = Hud.Panels.Select(p => p.Copy()).ToList();
        hudNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in Desk.Apps(seat)) hudNames[a.Key] = a.Label;
        var full = MyGuiManager.GetFullscreenRectangle();
        hudAspect = full.Height > 0 ? (float)full.Width / full.Height : 16f / 9;
        if (hudSel >= hudWork.Count) hudSel = hudWork.Count - 1;

        // ---- the switch, the preview, each panel's switch
        Column(LeftLabelX, LeftControlX, HudControlW, top + 0.01f);
        columnTop = top;
        Check("HUD panels on", "Draws the panels flat on your HUD whenever you sit in a seat, in first or third person, with or " +
            "without the seat's virtual screens (/vd hud).", s.HudOn, v => Set(x => x.HudOn = v));
        Check("Transparent panels", "Leave out the panels' dark backing and the apps' own dark boxes: only the lines, text and bright " +
            "marks are drawn over the game. Off, the panels are solid like a screen.", s.HudTransparent, v => Set(x => x.HudTransparent = v));
        hudPreview = new Vector4(LeftLabelX, y - 0.006f, HudPreviewW, HudPreviewH);
        y += HudPreviewH + 0.004f;
        Section("PANELS (" + hudWork.Count + " OF " + Hud.Slots + ")");
        if (hudWork.Count == 0) Note("No HUD panels yet: Add panel, or Copy the desk.");
        Switches(hudWork.Count, i => hudWork[i].On, i => NameOf(hudWork[i].App), hudSel,
            (i, v) => Hud.Change(list => { if (i < list.Count) list[i].On = v; }), "/vd hud panel");
        EndColumn();

        // ---- the picked panel, the layout, the profiles
        Column(0.11f, 0.24f, 0.2f, top);
        if (hudSel >= 0 && hudSel < hudWork.Count)
        {
            var p = hudWork[hudSel];
            int sel = hudSel;
            Section("PANEL " + (sel + 1) + "  ·  " + (p.H * 100).ToString("0", CultureInfo.InvariantCulture) + "% HIGH");
            AppRow("App", Desk.Apps(seat), p.App, key => { Hud.Change(list => list[sel].App = key ?? ""); RecreateControls(false); }, wide: true);
            var shapes = new[] { ScreenShape.Square, ScreenShape.Wide, ScreenShape.Classic };
            Combo("Shape", "The game's own LCD shapes: Square like the LCD Panel, Wide like the Wide LCD, and 4:3 like the camera feeds.",
                shapes.Select(DeskLayout.ShapeName).ToList(), Array.IndexOf(shapes, p.Shape), i =>
                {
                    Hud.Change(list =>
                    {
                        var q = list[sel];
                        float h = q.H;
                        q.Shape = shapes[i];
                        q.W = h * q.Aspect;
                        Hud.FitTo(q, hudAspect);
                    });
                    RecreateControls(false);
                });
            HalfButtons("Smaller", "A tenth smaller (mouse wheel down over the preview).", () => HudResize(1 / 1.1f),
                        "Bigger", "A tenth bigger (mouse wheel up over the preview).", () => HudResize(1.1f));
        }
        else if (extSel != null)
        {
            Section(extSel.Value.Owner.ToUpperInvariant());
            Note(extSel.Value.Name + ": drag it to move it, its corner to resize it. " + extSel.Value.Owner + " keeps the change as if you'd set it there.");
        }
        else Section("PANEL");
        HalfButtons("Remove", "Takes the picked panel away; the ones after it move up a number.", () =>
        {
            if (hudSel < 0 || hudSel >= hudWork.Count) return;
            int sel = hudSel;
            Hud.Change(list => list.RemoveAt(sel));
            hudSel = Math.Max(0, sel - 1);
            RecreateControls(false);
        }, "Add panel", hudWork.Count < Hud.Slots ? "A new 4:3 panel at the left edge of the display." : "Up to " + Hud.Slots + " panels.", () =>
        {
            if (hudWork.Count >= Hud.Slots) { note = "The HUD has up to " + Hud.Slots + " panels."; RecreateControls(false); return; }
            var p = new HudPanel { App = "", X = 0.01f, Y = 0.08f + 0.05f * hudWork.Count, W = 0.3f, Shape = ScreenShape.Classic, On = true };
            Hud.FitTo(p, hudAspect);
            Hud.Change(list => list.Add(p));
            Set(x => x.HudOn = true);
            hudSel = hudWork.Count;
            RecreateControls(false);
        });

        Section("LAYOUT");
        Combo("Frame", "The thin edge round each HUD panel: the theme's, none, or a colour.", Frames.Names, Frames.IndexOf(s.HudFrame),
            i => Set(x => x.HudFrame = Frames.Keys[i]));
        Button("Copy the desk", "Replaces the HUD panels with the virtual screens of the seat picked on the Screens tab (the seat you're in, " +
            "or the default desk), placed where they are in your view looking straight ahead. Save a profile first to keep the panels now.", () =>
        {
            var desk = Desk.DeskFor(seat);
            var copied = Hud.FromDesk(desk, Fov(), hudAspect);
            if (copied.Count == 0) { note = "That desk has no apps to copy."; RecreateControls(false); return; }
            string text = Hud.Format(copied);
            VdConfig.Change(x => { x.Hud = text; x.HudOn = true; });
            hudSel = 0;
            note = "Copied " + copied.Count + " screen(s) from " + (seat == null ? "the default desk" : "this seat's desk") + " onto the HUD.";
            RecreateControls(false);
        }, labelled: false);
        y += RowH;

        ProfileRows(Hud.Profiles().Select(x => x.Name).ToList(), s.HudProfile,
            "Puts a saved setup's panels on the HUD (and switches the HUD on). /vd hud <name>, or /vd hud next for the next one.",
            Hud.Load, ref profileName, s.HudProfile, Hud.Save, Hud.Delete);
        EndColumn();
    }

    private string NameOf(string app) =>
        string.IsNullOrEmpty(app) ? "no app" : hudNames != null && hudNames.TryGetValue(app, out var n) ? n : app;

    private void HudResize(float factor)
    {
        if (hudSel < 0 || hudSel >= hudWork.Count) return;
        int sel = hudSel;
        Hud.Change(list =>
        {
            var q = list[sel];
            float cx = q.X + q.W / hudAspect / 2, cy = q.Y + q.H / 2;
            q.W = MathHelper.Clamp(q.W * factor, Hud.MinW, Hud.MaxW);
            q.X = cx - q.W / hudAspect / 2;
            q.Y = cy - q.H / 2;
            Hud.FitTo(q, hudAspect);
        });
        RecreateControls(false);
    }

    private void HudSave()
    {
        string text = Hud.Format(hudWork);
        VdConfig.Change(x => x.Hud = text);
    }

    /// <summary>The mouse over the preview, as a fraction of the display (0..1 each way).</summary>
    private bool HudMouse(out float fx, out float fy)
    {
        var m = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(MyGuiManager.MouseCursorPosition);
        fx = fy = 0;
        if (hudBoxPx.Width <= 0) return false;
        fx = (m.X - hudBoxPx.X) / hudBoxPx.Width;
        fy = (m.Y - hudBoxPx.Y) / hudBoxPx.Height;
        return fx >= 0 && fx <= 1 && fy >= 0 && fy <= 1;
    }

    /// <summary>The HUD preview's mouse and keys; true when it used the input.</summary>
    private bool HudInput()
    {
        if (page != HudPage || hudWork == null || hudPreview == null) return false;
        var input = MyInput.Static;
        bool inside = HudMouse(out float fx, out float fy);
        if (extDragging || extResizing)
        {
            if (input.IsLeftMousePressed())
            {
                if (extDragging)
                {
                    extRect.X = MathHelper.Clamp(Snap(fx - hudGrabX), 0, 1 - extRect.Z);
                    extRect.Y = MathHelper.Clamp(Snap(fy - hudGrabY), 0, 1 - extRect.W);
                }
                else
                {
                    // keeps its shape: the plugin's parts have their own proportions
                    float ratio = extRect.W / Math.Max(0.001f, extRect.Z);
                    float w = Math.Max(0.02f, Math.Max(fx - extRect.X, (fy - extRect.Y) / Math.Max(0.001f, ratio)));
                    w = Math.Min(w, Math.Min(1 - extRect.X, (1 - extRect.Y) / Math.Max(0.001f, ratio)));
                    extRect.Z = w; extRect.W = w * ratio;
                }
                return true;
            }
            extDragging = extResizing = false;
            if (extSel != null && !(Hud.Areas?.Move(extSel.Value.Owner, extSel.Value.Name, extRect) ?? false))
                note = extSel.Value.Owner + " didn't take the move.";
            RecreateControls(false);
            return true;
        }
        if (hudDragging || hudResizing)
        {
            if (input.IsLeftMousePressed())
            {
                var p = hudWork[hudSel];
                if (hudDragging)
                {
                    p.X = Snap(fx - hudGrabX);
                    p.Y = Snap(fy - hudGrabY);
                }
                else p.W = Math.Max((fx - p.X) * hudAspect, (fy - p.Y) * p.Aspect);
                Hud.FitTo(p, hudAspect);
                return true;
            }
            hudDragging = hudResizing = false;
            HudSave();
            RecreateControls(false);
            return true;
        }
        if (inside && input.IsNewLeftMousePressed())
        {
            float handle = 10f / Math.Max(1, hudBoxPx.Height);
            // another plugin's picked area: its corner resizes it
            if (extSel != null && ExtArea(extSel.Value, out var er)
                && Math.Abs(fx - (er.X + er.Z)) < handle / hudAspect * 1.5f && Math.Abs(fy - (er.Y + er.W)) < handle * 1.5f)
            {
                extRect = er; extResizing = true; return true;
            }
            if (extSel == null && hudSel >= 0 && hudSel < hudWork.Count)
            {
                var p = hudWork[hudSel];
                if (Math.Abs(fx - (p.X + p.W / hudAspect)) < handle / hudAspect * 1.5f && Math.Abs(fy - (p.Y + p.H)) < handle * 1.5f) { hudResizing = true; return true; }
            }
            for (int i = hudWork.Count - 1; i >= 0; i--)
            {
                var p = hudWork[i];
                if (fx < p.X || fx > p.X + p.W / hudAspect || fy < p.Y || fy > p.Y + p.H) continue;
                bool changed = hudSel != i || extSel != null;
                hudSel = i;
                extSel = null;
                hudGrabX = fx - p.X; hudGrabY = fy - p.Y;
                if (changed) RecreateControls(false);
                hudDragging = true;
                return true;
            }
            // under our panels: another plugin's area that it lets us move (the game's own can't be)
            if (hudOthers != null)
                for (int i = hudOthers.Count - 1; i >= 0; i--)
                {
                    var o = hudOthers[i];
                    var r = o.Item3;
                    if (o.Item1 == ProtogenVirtualDisplays.Api.HudAreasVanilla.Owner || r.Z * r.W > 0.9f) continue;
                    if (fx < r.X || fx > r.X + r.Z || fy < r.Y || fy > r.Y + r.W) continue;
                    if (!ProtogenVirtualDisplays.Api.HudAreasApi.CanMove(o.Item1))
                    {
                        note = o.Item1 + "'s " + o.Item2 + " is moved in its own settings" + (string.IsNullOrEmpty(o.Item5) ? "." : ": " + o.Item5 + ".");
                        RecreateControls(false);
                        return true;
                    }
                    bool changed = extSel == null || extSel.Value.Owner != o.Item1 || extSel.Value.Name != o.Item2;
                    extSel = (o.Item1, o.Item2);
                    extRect = r;
                    hudGrabX = fx - r.X; hudGrabY = fy - r.Y;
                    extDragging = true;
                    if (changed) { hudSel = -1; RecreateControls(false); }
                    return true;
                }
            return true;
        }
        if (inside)
        {
            int wheel = input.DeltaMouseScrollWheelValue();
            if (wheel != 0 && hudSel >= 0) { HudResize(wheel > 0 ? 1.1f : 1 / 1.1f); return true; }
        }
        if (hudSel >= 0 && hudSel < hudWork.Count && !(FocusedControl is MyGuiControlCombobox) && !(FocusedControl is MyGuiControlTextbox))
        {
            float step = 0.005f;
            int dx = input.IsNewKeyPressed(MyKeys.Left) ? -1 : input.IsNewKeyPressed(MyKeys.Right) ? 1 : 0;
            int dy = input.IsNewKeyPressed(MyKeys.Up) ? -1 : input.IsNewKeyPressed(MyKeys.Down) ? 1 : 0;
            if (dx != 0 || dy != 0)
            {
                int sel = hudSel;
                Hud.Change(list => { var q = list[sel]; q.X += dx * step; q.Y += dy * step; Hud.FitTo(q, hudAspect); });
                RecreateControls(false);
                return true;
            }
        }
        return false;
    }

    /// <summary>Another plugin's area as last drawn.</summary>
    private bool ExtArea((string Owner, string Name) key, out Vector4 rect)
    {
        rect = Vector4.Zero;
        if (hudOthers == null) return false;
        foreach (var o in hudOthers)
            if (o.Item1 == key.Owner && o.Item2 == key.Name) { rect = o.Item3; return true; }
        return false;
    }

    /// <summary>A box's edges, solid, or dashed with dashes this long.</summary>
    private static void Outline(VdCanvas c, float x, float y, float w, float h, float t, Color col, float dash)
    {
        if (dash <= 0)
        {
            c.Rect(x, y, w, t, col); c.Rect(x, y + h - t, w, t, col); c.Rect(x, y, t, h, col); c.Rect(x + w - t, y, t, h, col);
            return;
        }
        for (float d = 0; d < w; d += dash * 2)
        {
            float l = Math.Min(dash, w - d);
            c.Rect(x + d, y, l, t, col); c.Rect(x + d, y + h - t, l, t, col);
        }
        for (float d = 0; d < h; d += dash * 2)
        {
            float l = Math.Min(dash, h - d);
            c.Rect(x, y + d, t, l, col); c.Rect(x + w - t, y + d, t, l, col);
        }
    }

    /// <summary>Steps of half a percent, and the display's edges and middle within one percent.</summary>
    private static float Snap(float v)
    {
        v = (float)Math.Round(v / 0.005f) * 0.005f;
        if (Math.Abs(v) < 0.01f) return 0;
        return v;
    }

    /// <summary>Your display with the HUD panels on it, the picked one with its corner handle.</summary>
    private void DrawHudPreview(Vector4 pv)
    {
        var tl = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(GetPosition() + new Vector2(pv.X, pv.Y));
        var br = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(GetPosition() + new Vector2(pv.X + pv.Z, pv.Y + pv.W));
        float bw = br.X - tl.X, bh = br.Y - tl.Y;
        float dw = Math.Min(bw, bh * hudAspect), dh = dw / hudAspect;
        float ox = (float)Math.Round(tl.X + (bw - dw) / 2), oy = (float)Math.Round(tl.Y + (bh - dh) / 2);
        hudBoxPx = new RectangleF(ox, oy, dw, dh);
        float u = MyGuiManager.GetSafeFullscreenRectangle().Height / 1080f;
        float line = Math.Max(1, (float)Math.Round(u));

        var c = canvas;
        c.Clear();
        c.Rect(ox, oy, dw, dh, new Color(0, 0, 0, 170));
        var edge = new Color(255, 255, 255, 40);
        c.Rect(ox, oy, dw, line, edge); c.Rect(ox, oy + dh - line, dw, line, edge); c.Rect(ox, oy, line, dh, edge); c.Rect(ox + dw - line, oy, line, dh, edge);
        // the middle of the display (your crosshair)
        var mid = new Color(255, 190, 90, 90);
        c.Rect(ox + dw / 2 - 6 * u, oy + dh / 2 - line / 2, 12 * u, line, mid);
        c.Rect(ox + dw / 2 - line / 2, oy + dh / 2 - 6 * u, line, 12 * u, mid);

        // the game's own HUD parts (grey) and the other plugins' (blue), under our panels: faint while they're hidden,
        // dashed for the ones that only come up for a while (Api/HudAreasApi.cs, HudAreasVanilla.cs)
        var others = Hud.Areas?.Others();
        hudOthers = others;
        var labels = new List<RectangleF>();
        if (others != null)
            for (int pass = 0; pass < 2; pass++)
                foreach (var o in others)
                {
                    bool game = o.Item1 == ProtogenVirtualDisplays.Api.HudAreasVanilla.Owner;
                    if (game != (pass == 0)) continue;
                    var r = o.Item3;
                    bool picked = extSel != null && extSel.Value.Owner == o.Item1 && extSel.Value.Name == o.Item2;
                    if (picked && (extDragging || extResizing)) r = extRect;
                    if (r.Z <= 0 || r.W <= 0) continue;
                    // full-screen ones (a camera view) are left out: they cover the HUD anyway while they're up
                    if (r.Z * r.W > 0.9f) continue;
                    float x = ox + MathHelper.Clamp(r.X, 0, 1) * dw, yy = oy + MathHelper.Clamp(r.Y, 0, 1) * dh;
                    float w = Math.Min(r.Z * dw, ox + dw - x), h = Math.Min(r.W * dh, oy + dh - yy);
                    if (w < 2 || h < 2) continue;
                    bool shown = o.Item4, temp = o.Item6;
                    var fill = game ? new Color(150, 150, 150, shown ? 40 : 20) : new Color(60, 140, 220, shown ? 45 : 22);
                    var oc = game ? new Color(185, 185, 185, shown ? 190 : 130) : new Color(110, 180, 255, shown ? 220 : 150);
                    var tc = game ? new Color(215, 215, 215, shown ? 230 : 175) : new Color(170, 210, 255, shown ? 240 : 185);
                    if (!temp) c.Rect(x, yy, w, h, fill);
                    Outline(c, x, yy, w, h, line, oc, temp ? 6 * u : 0);
                    if (picked)
                    {
                        Outline(canvasTop, x, yy, w, h, line * 2, new Color(255, 191, 90), temp ? 6 * u : 0);
                        float hs = 10 * u;
                        canvasTop.Rect(x + w - hs, yy + h - hs, hs, hs, new Color(255, 191, 90));
                    }
                    float px = Math.Max(8 * u, Math.Min(13 * u, h * 0.3f));
                    int chars = Math.Max(4, (int)((w - 4 * u) / (px * 0.5f)));
                    string label = Short((game ? "Game: " : o.Item1 + ": ") + o.Item2 + (shown ? "" : " (hidden)"), chars);
                    bool move = !game && !string.IsNullOrEmpty(o.Item5) && h > px * 2.6f;
                    // the label goes at the box's top-left, or its bottom-left if that's taken by a neighbour's; with no free
                    // place it's left off (the outline still shows)
                    float lw = Math.Min(w - 4 * u, label.Length * px * 0.5f), lh = px * (move ? 2.1f : 1.15f);
                    float? ty = null;
                    foreach (var cand in new[] { yy + 2 * u, yy + h - lh - 2 * u })
                    {
                        var rect = new RectangleF(x + 3 * u, cand, lw, lh);
                        bool clash = false;
                        foreach (var l in labels) if (l.X < rect.X + rect.Width && rect.X < l.X + l.Width && l.Y < rect.Y + rect.Height && rect.Y < l.Y + l.Height) { clash = true; break; }
                        if (!clash) { ty = cand; labels.Add(rect); break; }
                    }
                    if (ty == null) continue;
                    c.Text(label, x + 3 * u, ty.Value, px, tc, ProtogenVirtualDisplays.Align.Left, false);
                    // where to move it, on the next line when there's room
                    if (move)
                        c.Text(Short("Move: " + o.Item5, chars + chars / 4), x + 3 * u, ty.Value + px * 1.15f, px * 0.8f, tc, ProtogenVirtualDisplays.Align.Left, false);
                }

        c.Replay(0, 0);

        // our panels: each app drawn as it looks on the HUD (in a seat), then the edges, numbers and handle over them
        var t = canvasTop;
        Desk.NextPreviewFrame();
        for (int i = 0; i < hudWork.Count; i++)
        {
            var p = hudWork[i];
            bool sel = i == hudSel && extSel == null;
            float x = (float)Math.Round(ox + p.X * dw), yy = (float)Math.Round(oy + p.Y * dh);
            float w = (float)Math.Round(p.W / hudAspect * dw), h = (float)Math.Round(p.H * dh);
            bool drawn = false;
            if (p.On)
                try { drawn = Desk.DrawPreview(i, p.App, x, yy, w, h); }
                catch (Exception ex) { Plugin.Log.Throttled("HUD preview app failed: " + ex.Message); }
            float px = Math.Max(9 * u, Math.Min(22 * u, h * 0.24f));
            if (!drawn)
            {
                byte a = p.On ? (byte)235 : (byte)120;
                t.Rect(x, yy, w, h, sel ? new Color(70, 52, 20, a) : new Color(34, 40, 48, a));
                t.Text((i + 1).ToString(), x + w / 2, yy + h / 2 - px * 1.1f, px * 1.1f, sel ? new Color(255, 210, 140) : new Color(220, 225, 230, p.On ? 255 : 140),
                    ProtogenVirtualDisplays.Align.Center, false);
                int chars = Math.Max(4, (int)(w / (px * 0.42f)));
                string name = p.On ? NameOf(p.App) : NameOf(p.App) + " (off)";
                t.Text(Short(name, chars), x + w / 2, yy + h / 2 + px * 0.2f, px * 0.55f, new Color(200, 205, 210, p.On ? 220 : 130), ProtogenVirtualDisplays.Align.Center, false);
            }
            else
            {
                // its number in the corner, so the tick boxes below still match up
                float bs = Math.Max(12 * u, px * 0.9f);
                t.Rect(x, yy, bs, bs, sel ? new Color(255, 191, 90, 230) : new Color(20, 24, 30, 200));
                t.Text((i + 1).ToString(), x + bs / 2, yy + bs * 0.12f, bs * 0.75f, sel ? new Color(30, 22, 8) : new Color(220, 225, 230),
                    ProtogenVirtualDisplays.Align.Center, false);
            }
            var ec = sel ? new Color(255, 191, 90) : p.On ? new Color(150, 160, 170, 200) : new Color(110, 110, 110, 150);
            float e = sel ? line * 2 : line;
            t.Rect(x, yy, w, e, ec); t.Rect(x, yy + h - e, w, e, ec); t.Rect(x, yy, e, h, ec); t.Rect(x + w - e, yy, e, h, ec);
            if (sel)
            {
                float hs = 10 * u;
                t.Rect(x + w - hs, yy + h - hs, hs, hs, new Color(255, 191, 90));
            }
        }
        t.Replay(0, 0);
        t.Clear();
    }
}
