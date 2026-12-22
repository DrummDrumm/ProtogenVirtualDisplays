using System;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;

namespace ProtogenVirtualDisplays;

/// <summary>
/// How an app's DETAILS and PANELS pages and its corner buttons look: the colours, key shapes, frames and rules of the
/// screen they belong to. Drawing only, so the preview can run it.
/// </summary>
internal sealed class Look
{
    /// <summary>A key's outline: a thin box, round ends, a corner cut off, a lit lip along the bottom, or a raised block.</summary>
    internal enum Key { Box, Pill, Cut, Lip, Block }
    /// <summary>What runs round the page.</summary>
    internal enum Edge { None, Thin, Brackets, Cut, Bezel, Dotted, Screws }
    /// <summary>The line under the tabs and above the footer.</summary>
    internal enum Rule { Line, Double, Ticks, Pins, Dots }
    /// <summary>What's behind the rows.</summary>
    internal enum Ground { Plain, Grid, Scan }

    /// <summary>The page's colour, a key's face, the rows' stripe.</summary>
    public Color Bg, Face, Stripe;
    /// <summary>Titles and keys, its quieter lines, the block names and the ones switched off.</summary>
    public Color Main, Line, Text, Dim;
    /// <summary>A lit key (ON, the open tab) and its writing; the blocks' second switch when it's lit; a level bar; a warning.</summary>
    public Color Lit, Ink, Act, Bar, Warn = new Color(255, 90, 60);
    public Key Keys;
    public Edge Frame;
    public Rule Rules;
    public Ground Back;
    /// <summary>Titles in the label font, as on the screens that use it.</summary>
    public bool Label;

    private static Color Rgb(int r, int g, int b) => new Color(r, g, b);
    private static Color Mix(Color a, Color b, float f) => new Color((int)(a.R + (b.R - a.R) * f), (int)(a.G + (b.G - a.G) * f), (int)(a.B + (b.B - a.B) * f));

    // ------------------------------------------------------------------ one look per family of screens

    private static readonly Look Avionics = new Look
    {
        Bg = Rgb(5, 7, 7), Face = Rgb(8, 16, 11), Stripe = Rgb(9, 18, 12), Main = Rgb(95, 210, 115), Line = Rgb(60, 140, 78), Text = Rgb(176, 214, 184), Dim = Rgb(84, 116, 94),
        Lit = Rgb(95, 210, 115), Ink = Rgb(5, 7, 7), Act = Rgb(120, 200, 222), Bar = Rgb(95, 210, 115), Warn = Rgb(222, 72, 62), Frame = Edge.Brackets,
    };
    private static readonly Look Cockpit = new Look
    {
        Bg = Rgb(4, 6, 10), Face = Rgb(18, 46, 74), Stripe = Rgb(16, 22, 30), Main = Rgb(70, 214, 236), Line = Rgb(84, 100, 124), Text = Rgb(196, 214, 236), Dim = Rgb(84, 100, 124),
        Lit = Rgb(70, 214, 236), Ink = Rgb(4, 6, 10), Act = Rgb(232, 220, 186), Bar = Rgb(44, 132, 196), Warn = Rgb(228, 72, 94), Keys = Key.Block, Frame = Edge.Screws,
    };
    private static readonly Look Board = new Look
    {
        Bg = Rgb(4, 6, 10), Face = Rgb(8, 20, 16), Stripe = Rgb(10, 24, 20), Main = Rgb(150, 232, 132), Line = Rgb(48, 92, 52), Text = Rgb(196, 214, 236), Dim = Rgb(84, 100, 124),
        Lit = Rgb(150, 232, 132), Ink = Rgb(4, 6, 10), Act = Rgb(196, 224, 110), Bar = Rgb(70, 214, 236), Warn = Rgb(228, 72, 94), Keys = Key.Lip, Frame = Edge.Thin,
    };
    private static readonly Look Scanner = new Look
    {
        Bg = Rgb(4, 6, 10), Face = Rgb(8, 44, 40), Stripe = Rgb(8, 22, 24), Main = Rgb(196, 214, 236), Line = Rgb(84, 100, 124), Text = Rgb(196, 214, 236), Dim = Rgb(84, 100, 124),
        Lit = Rgb(232, 220, 186), Ink = Rgb(40, 40, 34), Act = Rgb(70, 214, 236), Bar = Rgb(22, 128, 104), Warn = Rgb(228, 72, 94), Keys = Key.Cut, Frame = Edge.Screws,
    };
    private static readonly Look Comms = new Look
    {
        Bg = Rgb(7, 12, 30), Face = Rgb(12, 22, 46), Stripe = Rgb(14, 24, 50), Main = Rgb(130, 205, 240), Line = Rgb(70, 120, 170), Text = Rgb(225, 235, 245), Dim = Rgb(70, 120, 170),
        Lit = Rgb(60, 150, 200), Ink = Rgb(225, 235, 245), Act = Rgb(240, 170, 70), Bar = Rgb(60, 150, 200), Warn = Rgb(255, 100, 80), Frame = Edge.Thin,
    };
    private static readonly Look Drives = new Look
    {
        Bg = Rgb(6, 12, 10), Face = Rgb(8, 20, 14), Stripe = Rgb(10, 24, 17), Main = Rgb(110, 255, 150), Line = Rgb(60, 170, 95), Text = Rgb(110, 255, 150), Dim = Rgb(45, 120, 70),
        Lit = Rgb(110, 255, 150), Ink = Rgb(6, 12, 10), Act = Rgb(110, 255, 150), Bar = Rgb(110, 255, 150), Warn = Rgb(255, 170, 80), Frame = Edge.Dotted, Rules = Rule.Dots,
    };
    private static readonly Look Feed = new Look
    {
        Bg = Rgb(14, 20, 32), Face = Rgb(20, 29, 45), Stripe = Rgb(20, 29, 45), Main = Rgb(228, 196, 78), Line = Rgb(40, 62, 86), Text = Rgb(190, 205, 222), Dim = Rgb(90, 105, 125),
        Lit = Rgb(232, 212, 70), Ink = Rgb(12, 14, 18), Act = Rgb(88, 212, 232), Bar = Rgb(90, 226, 122), Warn = Rgb(236, 70, 72), Frame = Edge.Bezel, Rules = Rule.Double, Label = true,
    };
    private static readonly Look FeedView = new Look
    {
        Bg = Rgb(22, 8, 11), Face = Rgb(34, 12, 17), Stripe = Rgb(36, 13, 18), Main = Rgb(255, 160, 170), Line = Rgb(130, 60, 72), Text = Rgb(255, 190, 196), Dim = Rgb(140, 80, 90),
        Lit = Rgb(238, 78, 96), Ink = Rgb(22, 8, 11), Act = Rgb(88, 212, 232), Bar = Rgb(238, 78, 96), Warn = Rgb(255, 225, 225), Frame = Edge.Thin,
    };
    private static readonly Look Fire = new Look
    {
        Bg = Rgb(20, 19, 18), Face = Rgb(14, 14, 14), Stripe = Rgb(31, 28, 24), Main = Rgb(232, 200, 72), Line = Rgb(170, 145, 55), Text = Rgb(236, 236, 226), Dim = Rgb(120, 105, 58),
        Lit = Rgb(95, 205, 240), Ink = Rgb(14, 16, 18), Act = Rgb(232, 200, 72), Bar = Rgb(195, 205, 215), Warn = Rgb(240, 70, 60), Frame = Edge.Cut, Back = Ground.Grid, Label = true,
    };
    private static readonly Look Scope = new Look
    {
        Bg = Rgb(16, 16, 72), Face = Rgb(24, 24, 88), Stripe = Rgb(24, 24, 84), Main = Rgb(200, 210, 255), Line = Rgb(80, 86, 165), Text = Rgb(225, 230, 255), Dim = Rgb(120, 126, 195),
        Lit = Rgb(200, 210, 255), Ink = Rgb(16, 16, 72), Act = Rgb(255, 255, 255), Bar = Rgb(200, 210, 255), Warn = Rgb(255, 120, 110), Frame = Edge.Thin,
    };
    private static readonly Look Master = new Look
    {
        Bg = Rgb(2, 6, 14), Face = Rgb(6, 16, 28), Stripe = Rgb(7, 18, 32), Main = Rgb(80, 200, 240), Line = Rgb(220, 205, 245), Text = Rgb(225, 240, 250), Dim = Rgb(110, 130, 150),
        Lit = Rgb(90, 245, 150), Ink = Rgb(2, 6, 14), Act = Rgb(230, 220, 90), Bar = Rgb(80, 200, 240), Warn = Rgb(240, 40, 85), Frame = Edge.Thin, Rules = Rule.Pins, Back = Ground.Grid, Label = true,
    };
    private static readonly Look Amber = new Look
    {
        Bg = Rgb(6, 4, 2), Face = Rgb(40, 20, 6), Stripe = Rgb(24, 12, 4), Main = Rgb(245, 120, 30), Line = Rgb(200, 92, 24), Text = Rgb(235, 205, 175), Dim = Rgb(140, 78, 36),
        Lit = Rgb(245, 120, 30), Ink = Rgb(24, 12, 4), Act = Rgb(70, 175, 235), Bar = Rgb(200, 230, 90), Warn = Rgb(255, 72, 40), Frame = Edge.Brackets, Rules = Rule.Ticks, Back = Ground.Grid,
    };
    private static readonly Look Reaction = new Look
    {
        Bg = Rgb(16, 18, 20), Face = Rgb(24, 26, 28), Stripe = Rgb(26, 29, 31), Main = Rgb(215, 220, 120), Line = Rgb(120, 124, 70), Text = Rgb(225, 230, 235), Dim = Rgb(120, 125, 132),
        Lit = Rgb(90, 200, 220), Ink = Rgb(12, 14, 16), Act = Rgb(235, 170, 90), Bar = Rgb(90, 200, 220), Warn = Rgb(230, 80, 68), Frame = Edge.Cut, Rules = Rule.Double, Label = true,
    };
    private static readonly Look Reactor = new Look
    {
        Bg = Rgb(9, 11, 22), Face = Rgb(17, 20, 36), Stripe = Rgb(17, 20, 36), Main = Rgb(120, 236, 96), Line = Rgb(64, 76, 118), Text = Rgb(232, 222, 196), Dim = Rgb(110, 118, 150),
        Lit = Rgb(120, 236, 96), Ink = Rgb(9, 20, 12), Act = Rgb(255, 150, 60), Bar = Rgb(120, 236, 96), Warn = Rgb(236, 92, 80), Frame = Edge.Thin, Label = true,
    };
    private static readonly Look Holo = new Look
    {
        Bg = Rgb(4, 9, 15), Face = Rgb(7, 20, 30), Stripe = Rgb(8, 22, 32), Main = Rgb(90, 220, 255), Line = Rgb(46, 92, 112), Text = Rgb(170, 236, 255), Dim = Rgb(84, 150, 176),
        Lit = Rgb(90, 220, 255), Ink = Rgb(4, 9, 15), Act = Rgb(255, 172, 60), Bar = Rgb(90, 220, 255), Warn = Rgb(255, 96, 74), Frame = Edge.Brackets, Back = Ground.Scan,
    };
    private static readonly Look Services = new Look
    {
        Bg = Rgb(4, 7, 12), Face = Rgb(14, 30, 48), Stripe = Rgb(12, 34, 50), Main = Rgb(226, 232, 64), Line = Rgb(226, 232, 64), Text = Rgb(232, 240, 246), Dim = Rgb(92, 118, 140),
        Lit = Rgb(170, 226, 72), Ink = Rgb(6, 10, 16), Act = Rgb(70, 198, 232), Bar = Rgb(70, 198, 232), Warn = Rgb(236, 72, 72), Frame = Edge.Cut,
    };
    private static readonly Look Ship = new Look
    {
        Bg = Rgb(12, 9, 10), Face = Rgb(30, 23, 19), Stripe = Rgb(28, 21, 17), Main = Rgb(246, 146, 48), Line = Rgb(232, 222, 200), Text = Rgb(232, 222, 200), Dim = Rgb(110, 100, 88),
        Lit = Rgb(40, 205, 225), Ink = Rgb(12, 9, 10), Act = Rgb(242, 196, 70), Bar = Rgb(246, 146, 48), Warn = Rgb(230, 80, 60), Keys = Key.Pill, Frame = Edge.Thin, Rules = Rule.Dots,
    };
    private static readonly Look Tunnel = new Look
    {
        Bg = Rgb(6, 12, 38), Face = Rgb(12, 24, 66), Stripe = Rgb(11, 21, 58), Main = Rgb(110, 170, 255), Line = Rgb(40, 80, 200), Text = Rgb(238, 228, 196), Dim = Rgb(100, 116, 160),
        Lit = Rgb(70, 130, 255), Ink = Rgb(240, 244, 255), Act = Rgb(238, 228, 196), Bar = Rgb(70, 130, 255), Warn = Rgb(255, 110, 84), Frame = Edge.Brackets,
    };
    private static readonly Look Weapons = new Look
    {
        Bg = Rgb(6, 10, 26), Face = Rgb(12, 26, 52), Stripe = Rgb(12, 24, 48), Main = Rgb(90, 200, 245), Line = Rgb(50, 120, 180), Text = Rgb(220, 235, 250), Dim = Rgb(70, 110, 150),
        Lit = Rgb(40, 130, 200), Ink = Rgb(220, 235, 250), Act = Rgb(240, 170, 70), Bar = Rgb(40, 130, 200), Warn = Rgb(255, 100, 80), Frame = Edge.Thin, Rules = Rule.Ticks, Label = true,
    };

    /// <summary>The plain cards (Status, Fuel, Cargo...): the player's own theme.</summary>
    private static Look Card => new Look
    {
        Bg = Mix(Color.Black, VdTheme.Main, 0.04f), Face = Mix(Color.Black, VdTheme.Main, 0.1f), Stripe = Mix(Color.Black, VdTheme.Main, 0.08f), Main = VdTheme.Main, Line = Mix(Color.Black, VdTheme.Main, 0.6f),
        Text = VdTheme.Text, Dim = VdTheme.Dim, Lit = VdTheme.Main, Ink = Color.Black, Act = VdTheme.Main, Bar = VdTheme.Main,
    };

    /// <summary>The look of an app, or of the app a panel belongs to.</summary>
    public static Look Of(string key)
    {
        switch (Panels.ByKey(key)?.ParentKey ?? key)
        {
            case ShipApps.AviFlight: case ShipApps.AviDrives: case ShipApps.AviSensors: case ShipApps.AviSystems: case ShipApps.AviStrip: return Avionics;
            case ShipApps.CkBoard: return Board;
            case ShipApps.CkScanner: return Scanner;
            case ShipApps.CkOhl: case ShipApps.CkOhr: case ShipApps.CkThrust: case ShipApps.CkTelemetry: case ShipApps.CkDock: case ShipApps.CkReticle:
            case ShipApps.CkAll: case ShipApps.CkColumns: return Cockpit;
            case ShipApps.Comms: return Comms;
            case ShipApps.Drives: return Drives;
            case ShipApps.Feed: return Feed;
            case ShipApps.FeedView: return FeedView;
            case ShipApps.Fire: return Fire;
            case ShipApps.Scope: return Scope;
            case ShipApps.Master: case ShipApps.Master2: return Master;
            case ShipApps.Hull: case ShipApps.PowerGrid: return Amber;
            case ShipApps.Reaction: return Reaction;
            case ShipApps.Reactor: return Reactor;
            case ShipApps.ReactorHolo: return Holo;
            case ShipApps.Svc: case ShipApps.SvcAir: case ShipApps.SvcList: case ShipApps.SvcTanks: return Services;
            case ShipApps.Console: case ShipApps.ConsolePower: return Ship;
            case ShipApps.Tunnel: return Tunnel;
            case ShipApps.Weapons: case ShipApps.Railgun: return Weapons;
            default: return Card;
        }
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>The page's colour, what's behind the rows and the frame round it. Returns how far in the page starts.</summary>
    public float Page(IPaint p, float W, float H)
    {
        p.Rect(0, 0, W, H, Bg);
        float u = Math.Max(1, Math.Min(W, H) / 400f);
        if (Back == Ground.Grid)
        {
            float step = Math.Max(16, Math.Min(W, H) / 18);
            var g = Mix(Bg, Main, 0.09f);
            for (float x = step; x < W; x += step) p.Rect(x, 0, 1, H, g);
            for (float y = step; y < H; y += step) p.Rect(0, y, W, 1, g);
        }
        else if (Back == Ground.Scan)
        {
            float step = Math.Max(4, H / 90);
            var g = Mix(Bg, Main, 0.05f);
            for (float y = step; y < H; y += step) p.Rect(0, y, W, 1, g);
        }
        float a = 2 * u, x1 = W - a, y1 = H - a, k = 14 * u;
        switch (Frame)
        {
            case Edge.None: return 4;
            case Edge.Thin: Box(p, a, a, x1, y1, 1.5f * u, Line); break;
            case Edge.Brackets:
                Box(p, a, a, x1, y1, 1, Mix(Bg, Line, 0.3f));
                for (int i = 0; i < 4; i++)
                {
                    bool r = i % 2 == 1, b = i > 1;
                    p.Rect(r ? x1 - k : a, b ? y1 - 2 * u : a, k, 2 * u, Main);
                    p.Rect(r ? x1 - 2 * u : a, b ? y1 - k : a, 2 * u, k, Main);
                }
                break;
            case Edge.Cut:
                p.Line(a, a, x1 - k, a, 2 * u, Main); p.Line(x1 - k, a, x1, a + k, 2 * u, Main); p.Line(x1, a + k, x1, y1, 2 * u, Main);
                p.Line(x1, y1, a + k, y1, 2 * u, Main); p.Line(a + k, y1, a, y1 - k, 2 * u, Main); p.Line(a, y1 - k, a, a, 2 * u, Main);
                break;
            case Edge.Bezel:
                float z = 7 * u;
                Box(p, 0, 0, W, H, z, Rgb(112, 122, 132));
                p.Rect(0, 0, W, 2 * u, Rgb(160, 170, 180));
                p.Rect(0, H - 2 * u, W, 2 * u, Rgb(64, 72, 82)); p.Rect(W - 2 * u, 0, 2 * u, H, Rgb(64, 72, 82));
                for (int i = 0; i < 4; i++) p.Dot(i % 2 == 0 ? z / 2 + u : W - z / 2 - u, i < 2 ? z / 2 + u : H - z / 2 - u, 1.8f * u, Rgb(64, 72, 82));
                return z + 4 * u;
            case Edge.Dotted:
                float d = 8 * u;
                for (float x = a; x <= x1; x += d) { p.Dot(x, a, u, Line); p.Dot(x, y1, u, Line); }
                for (float y = a + d; y < y1; y += d) { p.Dot(a, y, u, Line); p.Dot(x1, y, u, Line); }
                break;
            case Edge.Screws:
                Box(p, a, a, x1, y1, 2.5f * u, Rgb(44, 56, 70));
                for (int i = 0; i < 4; i++) p.Dot(i % 2 == 0 ? a + 3 * u : x1 - 3 * u, i < 2 ? a + 3 * u : y1 - 3 * u, 2.5f * u, Rgb(120, 132, 140));
                break;
        }
        return 8 * u;
    }

    private static void Box(IPaint p, float x0, float y0, float x1, float y1, float th, Color c)
    {
        p.Rect(x0, y0, x1 - x0, th, c); p.Rect(x0, y1 - th, x1 - x0, th, c);
        p.Rect(x0, y0 + th, th, y1 - y0 - 2 * th, c); p.Rect(x1 - th, y0 + th, th, y1 - y0 - 2 * th, c);
    }

    /// <summary>A line across the page, at most 4 px high.</summary>
    public void Across(IPaint p, float x0, float x1, float y)
    {
        switch (Rules)
        {
            case Rule.Double: p.Rect(x0, y, x1 - x0, 2, Line); p.Rect(x0, y + 3, x1 - x0, 1, Mix(Bg, Line, 0.6f)); break;
            case Rule.Ticks:
                p.Rect(x0, y, x1 - x0, 1, Line);
                float step = Math.Max(6, (x1 - x0) / 60);
                for (float x = x0; x < x1; x += step) p.Rect(x, y + 1, 1, 2, Line);
                break;
            case Rule.Pins:
                p.Rect(x0 + 3, y + 1, x1 - x0 - 6, 2, Main);
                Box(p, x0, y, x0 + 4, y + 4, 1, Main); Box(p, x1 - 4, y, x1, y + 4, 1, Main);
                break;
            case Rule.Dots:
                float d = Math.Max(5, (x1 - x0) / 80);
                for (float x = x0 + 1; x < x1; x += d) p.Dot(x, y + 2, 1.2f, Line);
                break;
            default: p.Rect(x0, y + 1, x1 - x0, 1, Line); break;
        }
    }

    /// <summary>A row's stripe and, with a level (0-1), the bar along its bottom.</summary>
    public void Row(IPaint p, float x, float y, float w, float h, bool odd, float level, bool warn)
    {
        if (odd) p.Rect(x, y, w, h, Stripe);
        if (float.IsNaN(level)) return;
        float th = Math.Max(1.5f, h * 0.08f);
        p.Rect(x, y + h - th, w, th, Mix(Bg, Bar, 0.25f));
        p.Rect(x, y + h - th, w * Math.Max(0, Math.Min(1, level)), th, warn ? Warn : Bar);
    }

    /// <summary>A key's outline and face, in col; the writing's colour comes back.</summary>
    public Color Button(IPaint p, float x, float y, float w, float h, Color col, bool lit)
    {
        float r = h / 2, k = Math.Min(h * 0.35f, w * 0.2f);
        switch (Keys)
        {
            case Key.Pill:
                p.Rect(x + r, y, w - h, h, lit ? col : Face);
                if (lit) { p.Dot(x + r, y + r, r, col); p.Dot(x + w - r, y + r, r, col); break; }
                p.Rect(x + r, y, w - h, 1, col); p.Rect(x + r, y + h - 1, w - h, 1, col);
                for (int i = 0; i < 8; i++)
                {
                    double a = Math.PI * (i / 8.0 - 0.5), b = Math.PI * ((i + 1) / 8.0 - 0.5);
                    float q = r - 0.5f, ca = (float)Math.Cos(a) * q, sa = (float)Math.Sin(a) * q, cb = (float)Math.Cos(b) * q, sb = (float)Math.Sin(b) * q;
                    p.Line(x + w - r + ca, y + r + sa, x + w - r + cb, y + r + sb, 1.3f, col);
                    p.Line(x + r - ca, y + r + sa, x + r - cb, y + r + sb, 1.3f, col);
                }
                break;
            case Key.Cut:
            case Key.Lip:
                // the top right corner is cut off
                p.Rect(x, y, w - k, h, lit ? col : Face); p.Rect(x + w - k, y + k, k, h - k, lit ? col : Face);
                if (lit) for (int i = 0; i < 4; i++) p.Rect(x + w - k, y + i * k / 4, (i + 0.5f) * k / 4, k / 4, col);
                p.Rect(x, y, w - k, 1, col); p.Rect(x, y, 1, h, col); p.Rect(x + w - 1, y + k, 1, h - k, col);
                p.Line(x + w - k, y + 0.5f, x + w - 0.5f, y + k, 1.3f, col);
                float lip = Keys == Key.Lip ? Math.Max(2, h * 0.12f) : 1;
                p.Rect(x, y + h - lip, w, lip, col);
                break;
            case Key.Block:
                p.Rect(x, y, w, h, lit ? col : Face);
                Box(p, x, y, x + w, y + h, 1, Mix(Bg, col, 0.6f));
                p.Rect(x + 2, y + 2, Math.Min(w * 0.2f, h * 0.5f), 1, lit ? Color.White : col);
                break;
            default:
                p.Rect(x, y, w, h, lit ? col : Face);
                Box(p, x, y, x + w, y + h, 1, col);
                break;
        }
        // dark writing on a bright key, whichever of the colours lights it
        return !lit ? col : col.R * 0.3f + col.G * 0.59f + col.B * 0.11f > 150 ? Mix(Bg, Color.Black, 0.5f) : Ink;
    }
}
