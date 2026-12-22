using System;
using Sandbox.Game.Entities;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using VRage.Game.Definitions;
using VRage.Game.GUI.TextPanel;
using VRage.Utils;
using VRageMath;
using VRageRender;
using VRageRender.Messages;

namespace ProtogenVirtualDisplays;

internal enum Align { Left, Center, Right }

/// <summary>
/// The screens' colours and fonts: another plugin's theme when it hands one over (API SetTheme), else amber defaults.
/// </summary>
internal static class VdTheme
{
    public static Color Main, Dim, Accent, Text, Background;
    public static string Font, NumberFont;

    static VdTheme() => Reset();

    public static void Reset()
    {
        Main = new Color(255, 176, 0); Dim = new Color(120, 84, 20); Accent = new Color(255, 110, 20);
        Text = new Color(255, 226, 170); Background = new Color(10, 8, 4);
        Font = "White"; NumberFont = "Monospace";
    }

    public static void Set(Dictionary<string, object> theme)
    {
        if (theme == null) { Reset(); return; }
        Main = C(theme, "Main", Main); Dim = C(theme, "Dim", Dim); Accent = C(theme, "Accent", Accent);
        Text = C(theme, "Text", Text); Background = C(theme, "Background", Background);
        if (theme.TryGetValue("Font", out var f) && f is string fs && fs.Length > 0) Font = fs;
        if (theme.TryGetValue("NumberFont", out var nf) && nf is string ns && ns.Length > 0) NumberFont = ns;
    }

    private static Color C(Dictionary<string, object> t, string key, Color d)
    {
        if (!t.TryGetValue(key, out var v) || v == null) return d;
        if (v is Color c) return c;
        if (v is Vector4 v4) return new Color(v4);
        if (v is string s)
        {
            var p = s.Split(',');
            if (p.Length >= 3 && int.TryParse(p[0].Trim(), out int r) && int.TryParse(p[1].Trim(), out int g) && int.TryParse(p[2].Trim(), out int b))
                return new Color(r, g, b);
        }
        return d;
    }

    /// <summary>The colour at alpha a (0-1).</summary>
    public static Color A(Color c, float a) => new Color(c.R, c.G, c.B, (int)Math.Max(0, Math.Min(255, Math.Round(a * 255))));
}

/// <summary>
/// Draws on the HUD (screen pixels): recorded once, replayed every frame at wherever the screen is now.
/// </summary>
internal sealed class VdCanvas
{
    private const string Blank = "Textures\\GUI\\Blank.dds";

    private struct Cmd
    {
        public bool IsText;
        public string Tex;       // texture, or font for text
        public RectangleF Rect;  // text: X,Y = position, Width = scale
        public Color Color;
        public float Rotation;
        public string Text;
        public Align Align;
        // a mirrored LCD screen's own calls (LcdSprite, LcdText, PushClip, PopClip); 0 = the fields above
        public Kind Kind;
        public Vector2 Right;
        public int Font, Width;
        public MyRenderTextAlignmentEnum Justify;
    }

    private enum Kind { Plain, LcdSprite, LcdText, PushClip, PopClip }

    private readonly List<Cmd> cmds = new List<Cmd>();
    private static readonly Dictionary<string, float> lineHeights = new Dictionary<string, float>();

    public void Clear() { cmds.Clear(); Zones.Clear(); Wheels.Clear(); OffsetY = 0; }

    /// <summary>Somewhere to click: what a press does from the seat, and a name to show over it (null: none).</summary>
    internal struct ClickZone
    {
        public RectangleF Rect;
        public Action<MyCockpit> Press;
        public string Name;
        public ClickZone(RectangleF rect, Action<MyCockpit> press, string name) { Rect = rect; Press = press; Name = name; }
    }

    /// <summary>What was drawn to be clicked since the last clear; a later one lies over an earlier one.</summary>
    public readonly List<ClickZone> Zones = new List<ClickZone>();

    /// <summary>Where the mouse wheel does something, and what one notch does (+1 up, -1 down); a later one lies over an earlier one.</summary>
    public readonly List<(RectangleF Rect, Action<int> Turn)> Wheels = new List<(RectangleF, Action<int>)>();

    /// <summary>Moves what's drawn from now on down by this much (room for a strip above it).</summary>
    public float OffsetY;

    /// <summary>Draws it moved by (dx, dy): on the display, or into a render target (a panel's material) when target is set.</summary>
    public void Replay(float dx, float dy, string target = null)
    {
        foreach (var c in cmds)
        {
            if (c.Kind != Kind.Plain)
                ReplayLcd(c, dx, dy, target);
            else if (c.IsText)
            {
                float x = c.Rect.X + dx;
                if (c.Align != Align.Left)
                {
                    float w = Measure(c.Tex, c.Text, c.Rect.Width);
                    x -= c.Align == Align.Center ? w / 2 : w;
                }
                int font = (int)MyStringHash.GetOrCompute(c.Tex);
                var at = new Vector2((float)Math.Round(x), (float)Math.Round(c.Rect.Y + dy));
                if (c.Color.A > 40)
                    MyRenderProxy.DrawString(font, at + Vector2.One, new Color(0, 0, 0, (int)(c.Color.A * 0.7f)), c.Text, c.Rect.Width, float.PositiveInfinity, true, target);
                MyRenderProxy.DrawString(font, at, c.Color, c.Text, c.Rect.Width, float.PositiveInfinity, true, target);
            }
            else
            {
                var r = new RectangleF(c.Rect.X + dx, c.Rect.Y + dy, c.Rect.Width, c.Rect.Height);
                MyRenderProxy.DrawSprite(c.Tex, ref r, null, c.Color, c.Rotation, true, false, target);
            }
        }
    }

    private static void ReplayLcd(in Cmd c, float dx, float dy, string target)
    {
        var at = new Vector2(c.Rect.X + dx, c.Rect.Y + dy);
        switch (c.Kind)
        {
            case Kind.LcdSprite:
                MyRenderProxy.DrawSpriteAtlas(c.Tex, at, Vector2.Zero, Vector2.One, c.Right, Vector2.One, c.Color,
                                              new Vector2(c.Rect.Width, c.Rect.Height), true, target);
                break;
            case Kind.LcdText:
                MyRenderProxy.DrawStringAligned(c.Font, at, c.Color, c.Text, c.Rect.Width, float.PositiveInfinity, true, target, c.Width, c.Justify);
                break;
            case Kind.PushClip:
                MyRenderProxy.SpriteScissorPush(new Rectangle((int)at.X, (int)at.Y, (int)Math.Ceiling(c.Rect.Width), (int)Math.Ceiling(c.Rect.Height)), target);
                break;
            case Kind.PopClip:
                MyRenderProxy.SpriteScissorPop(target);
                break;
        }
    }

    // The calls the game makes to draw an LCD's sprites, for mirroring one: colours as given (not premultiplied here), as on
    // the LCD. A clip inside another is cut to both.

    public void LcdSprite(string texture, Vector2 centre, Vector2 halfSize, Vector2 right, Color color) =>
        cmds.Add(new Cmd { Kind = Kind.LcdSprite, Tex = texture, Rect = new RectangleF(centre.X, centre.Y + OffsetY, halfSize.X, halfSize.Y), Right = right, Color = color });

    public void LcdText(int font, Vector2 position, Color color, string text, float scale, int width, MyRenderTextAlignmentEnum justify) =>
        cmds.Add(new Cmd { Kind = Kind.LcdText, Font = font, Rect = new RectangleF(position.X, position.Y + OffsetY, scale, 0), Color = color, Text = text, Width = width, Justify = justify });

    public void PushClip(RectangleF rect) =>
        cmds.Add(new Cmd { Kind = Kind.PushClip, Rect = new RectangleF(rect.X, rect.Y + OffsetY, rect.Width, rect.Height) });

    public void PopClip() => cmds.Add(new Cmd { Kind = Kind.PopClip });

    /// <summary>Adds LCD sprites (MySprite, sized for HUD pixels) moved by (dx, dy): pictures handed over by another plugin.</summary>
    public void AddSprites(List<MySprite> sprites, float dx, float dy)
    {
        foreach (var s in sprites)
        {
            var col = s.Color ?? Color.White;
            var pre = new Color(col.R * col.A / 255, col.G * col.A / 255, col.B * col.A / 255, col.A);
            var pos = (s.Position ?? Vector2.Zero) + new Vector2(dx, dy);
            if (s.Type == SpriteType.TEXT)
            {
                if (col.A == 0 || string.IsNullOrEmpty(s.Data)) continue;
                var al = s.Alignment == TextAlignment.CENTER ? Align.Center : s.Alignment == TextAlignment.RIGHT ? Align.Right : Align.Left;
                cmds.Add(new Cmd { IsText = true, Tex = s.FontId ?? "White", Rect = new RectangleF(pos.X, pos.Y, s.RotationOrScale, 0), Color = pre, Text = s.Data, Align = al });
            }
            else if (s.Type == SpriteType.TEXTURE)
            {
                string tex = SpriteTexture(s.Data);
                var size = s.Size ?? Vector2.One;
                if (tex == null || col.A == 0 || size.X <= 0 || size.Y <= 0) continue;
                cmds.Add(new Cmd { Tex = tex, Rect = new RectangleF(pos.X - size.X / 2, pos.Y - size.Y / 2, size.X, size.Y), Color = pre, Rotation = s.RotationOrScale });
            }
        }
    }

    private static string SpriteTexture(string id)
    {
        switch (id)
        {
            case "SquareSimple": return Blank;
            case "Circle": return "Textures\\Sprites\\Circle.dds";
            case "CircleHollow": return "Textures\\Sprites\\Circle_Hollow.dds";
            case "Triangle": return "Textures\\Sprites\\Triangle.dds";
            case "RightTriangle": return "Textures\\Sprites\\Right_Triangle.dds";
            default: return null;
        }
    }

    // ------------------------------------------------------------------ the second screen (SecondScreen): drawn with GDI+

    /// <summary>A renderer call another plugin's app made while <see cref="SpriteRedirect.Capture"/> was this canvas: kept as it came (colours already premultiplied).</summary>
    public void RawSprite(string texture, RectangleF rect, Color color, float rotation) =>
        cmds.Add(new Cmd { Tex = texture, Rect = rect, Color = color, Rotation = rotation });

    public void RawText(string font, Vector2 at, Color color, string text, float scale) =>
        cmds.Add(new Cmd { IsText = true, Tex = font, Rect = new RectangleF(at.X, at.Y, scale, 0), Color = color, Text = text, Align = Align.Left });

    /// <summary>
    /// What's recorded, for the second screen's window to paint with GDI+, moved by (dx, dy): plain shapes (squares,
    /// circles, rings, triangles), text (placed and measured with the game's fonts, so it lines up as on the HUD) and clips.
    /// Pictures (camera feeds, textures from files) aren't drawn there.
    /// </summary>
    public void Export(List<SecondOp> into, float dx, float dy)
    {
        foreach (var c in cmds)
        {
            switch (c.Kind)
            {
                case Kind.PushClip:
                    into.Add(new SecondOp { Kind = SecondOp.KindClip, X = c.Rect.X + dx, Y = c.Rect.Y + dy, W = c.Rect.Width, H = c.Rect.Height });
                    continue;
                case Kind.PopClip:
                    into.Add(new SecondOp { Kind = SecondOp.KindUnclip });
                    continue;
                case Kind.LcdSprite:
                {
                    byte shape = ShapeOf(c.Tex);
                    if (shape == SecondOp.None || c.Color.A == 0) continue;
                    float w = c.Rect.Width * 2, h = c.Rect.Height * 2;
                    into.Add(new SecondOp { Kind = SecondOp.KindShape, Shape = shape, X = c.Rect.X - w / 2 + dx, Y = c.Rect.Y - h / 2 + dy, W = w, H = h,
                        Rot = (float)Math.Atan2(c.Right.Y, c.Right.X), Argb = Straight(c.Color) });
                    continue;
                }
                case Kind.LcdText:
                {
                    if (c.Color.A == 0 || string.IsNullOrEmpty(c.Text)) continue;
                    string font = MyStringHash.TryGet(c.Font).String ?? "White";
                    float w = Measure(font, c.Text, c.Rect.Width);
                    float x = c.Rect.X + dx - (c.Justify == MyRenderTextAlignmentEnum.Align_Center ? w / 2 : c.Justify == MyRenderTextAlignmentEnum.Align_Right ? w : 0);
                    into.Add(new SecondOp { Kind = SecondOp.KindText, X = x, Y = c.Rect.Y + dy, W = w, H = LineHeight(font) * c.Rect.Width, Text = c.Text,
                        Mono = font.IndexOf("mono", StringComparison.OrdinalIgnoreCase) >= 0, Argb = Straight(c.Color) });
                    continue;
                }
            }
            if (c.Color.A == 0) continue;
            if (c.IsText)
            {
                if (string.IsNullOrEmpty(c.Text)) continue;
                float w = Measure(c.Tex, c.Text, c.Rect.Width);
                float x = c.Rect.X + dx - (c.Align == Align.Center ? w / 2 : c.Align == Align.Right ? w : 0);
                into.Add(new SecondOp { Kind = SecondOp.KindText, X = x, Y = c.Rect.Y + dy, W = w, H = LineHeight(c.Tex) * c.Rect.Width, Text = c.Text,
                    Mono = (c.Tex ?? "").IndexOf("mono", StringComparison.OrdinalIgnoreCase) >= 0, Argb = Straight(c.Color) });
            }
            else
            {
                byte shape = ShapeOf(c.Tex);
                if (shape == SecondOp.None) continue;
                into.Add(new SecondOp { Kind = SecondOp.KindShape, Shape = shape, X = c.Rect.X + dx, Y = c.Rect.Y + dy, W = c.Rect.Width, H = c.Rect.Height,
                    Rot = c.Rotation, Argb = Straight(c.Color) });
            }
        }
    }

    /// <summary>The plain shapes the window can draw, by texture (the game's own sprite textures and the LCD sprite names).</summary>
    private static byte ShapeOf(string tex)
    {
        if (string.IsNullOrEmpty(tex)) return SecondOp.None;
        string t = tex.ToLowerInvariant();
        if (t.Contains("blank") || t.Contains("squaresimple") || t.EndsWith("white.dds") || t == "square") return SecondOp.Square;
        if (t.Contains("circle_hollow") || t.Contains("circlehollow")) return SecondOp.Ring;
        if (t.Contains("semicircle")) return SecondOp.None;
        if (t.Contains("circle")) return SecondOp.Circle;
        if (t.Contains("right_triangle") || t.Contains("righttriangle")) return SecondOp.RightTriangle;
        if (t.Contains("triangle")) return SecondOp.Triangle;
        return SecondOp.None;
    }

    /// <summary>A premultiplied colour as straight ARGB (one that isn't premultiplied, an LCD's, is kept as it is).</summary>
    private static uint Straight(Color c)
    {
        int a = c.A, r = c.R, g = c.G, b = c.B;
        if (a > 0 && a < 255 && r <= a && g <= a && b <= a) { r = r * 255 / a; g = g * 255 / a; b = b * 255 / a; }
        return (uint)a << 24 | (uint)r << 16 | (uint)g << 8 | (uint)b;
    }

    private static float LineHeight(string font)
    {
        font = font ?? "White";
        if (!lineHeights.TryGetValue(font, out var lh))
        {
            lh = MyFontDefinition.MeasureStringRaw(font, "Ag", 1f).Y;
            if (lh <= 0) lh = 30f;
            lineHeights[font] = lh;
        }
        return lh;
    }

    /// <summary>How many draw calls are recorded so far (to fade only what comes after).</summary>
    public int Count => cmds.Count;

    /// <summary>
    /// Fades the dark filled boxes recorded from index from on (an app's own panel shading) to keep of their strength, so a
    /// see-through background lets the game show through them too. Bright fills (bars, highlights, lit buttons), thin
    /// lines, text and anything covering most of the screen (a backdrop already at the setting) stay as they are.
    /// </summary>
    public void FadeFills(int from, float keep, float w, float h)
    {
        if (keep >= 0.999f) return;
        float big = w * h * 0.8f;
        for (int i = Math.Max(0, from); i < cmds.Count; i++)
        {
            var c = cmds[i];
            if (c.Kind != Kind.Plain || c.IsText || c.Tex != Blank || c.Rect.Width < 4 || c.Rect.Height < 4) continue;
            if (c.Rect.Width * c.Rect.Height >= big) continue;
            var col = c.Color;
            // premultiplied: the colour's own brightness at full strength
            float a = Math.Max(1, (int)col.A);
            if (Math.Max(col.R, Math.Max(col.G, col.B)) * 255f / a > 100) continue;
            c.Color = new Color((int)(col.R * keep), (int)(col.G * keep), (int)(col.B * keep), (int)(col.A * keep));
            cmds[i] = c;
        }
    }

    public void Rect(float x, float y, float w, float h, Color color, float rotation = 0)
    {
        if (color.A == 0 || w <= 0 || h <= 0) return;
        cmds.Add(new Cmd { Tex = Blank, Rect = new RectangleF(x, y + OffsetY, w, h), Color = Premul(color), Rotation = rotation });
    }

    /// <summary>A filled ellipse of radii rx, ry round (cx, cy).</summary>
    public void Circle(float cx, float cy, float rx, float ry, Color color)
    {
        if (color.A == 0 || rx <= 0 || ry <= 0) return;
        cmds.Add(new Cmd { Tex = "Textures\\Sprites\\Circle.dds", Rect = new RectangleF(cx - rx, cy - ry + OffsetY, 2 * rx, 2 * ry), Color = Premul(color) });
    }

    /// <summary>A texture (an LCD sprite's) in the rect, turned rotation radians round its centre.</summary>
    public void Sprite(string texture, float x, float y, float w, float h, Color color, float rotation)
    {
        if (color.A == 0 || w <= 0 || h <= 0) return;
        cmds.Add(new Cmd { Tex = texture, Rect = new RectangleF(x, y + OffsetY, w, h), Color = Premul(color), Rotation = rotation });
    }

    public void Text(string text, float x, float y, float px, Color color, Align align, bool mono)
    {
        string font = mono ? VdTheme.NumberFont : VdTheme.Font;
        cmds.Add(new Cmd { IsText = true, Tex = font, Rect = new RectangleF(x, y + OffsetY, Scale(font, px), 0), Color = Premul(color), Text = text, Align = align });
    }

    private static float Measure(string font, string text, float scale) => MyFontDefinition.MeasureStringRaw(font, text, scale).X;

    /// <summary>Font scale that gives a line of px pixels.</summary>
    private static float Scale(string font, float px)
    {
        if (!lineHeights.TryGetValue(font, out var lh))
        {
            lh = MyFontDefinition.MeasureStringRaw(font, "Ag", 1f).Y;
            if (lh <= 0) lh = 30f;
            lineHeights[font] = lh;
        }
        return px / lh;
    }

    /// <summary>The sprite renderer expects premultiplied alpha.</summary>
    private static Color Premul(Color c) => new Color(c.R * c.A / 255, c.G * c.A / 255, c.B * c.A / 255, c.A);
}

/// <summary>
/// Moves another plugin's drawing onto a panel: while Target is set (a virtual screen asking its app's plugin to draw), every
/// sprite and string sent to the renderer without a render target goes into that panel's target instead of the display.
/// </summary>
internal static class SpriteRedirect
{
    public static string Target;

    public static void Patch(Harmony harmony)
    {
        var prefix = new HarmonyMethod(typeof(SpriteRedirect).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic));
        // the calls an app draws with also go to the second screen's capture (each its own prefix: no argument array per call)
        var capture = new Dictionary<string, string>
        {
            ["DrawSprite"] = nameof(SpritePrefix), ["DrawSpriteExt"] = nameof(SpriteExtPrefix), ["DrawSpriteAtlas"] = nameof(AtlasPrefix),
            ["DrawString"] = nameof(StringPrefix), ["DrawStringAligned"] = nameof(AlignedPrefix),
            ["SpriteScissorPush"] = nameof(PushPrefix), ["SpriteScissorPop"] = nameof(PopPrefix),
        };
        int n = 0;
        foreach (var m in typeof(MyRenderProxy).GetMethods(BindingFlags.Static | BindingFlags.Public))
        {
            if (!(m.Name.StartsWith("Draw") || m.Name.StartsWith("SpriteScissor"))) continue;
            if (m.IsGenericMethodDefinition || !m.GetParameters().Any(p => p.Name == "targetTexture" && p.ParameterType == typeof(string))) continue;
            var own = capture.TryGetValue(m.Name, out var pn) ? new HarmonyMethod(typeof(SpriteRedirect).GetMethod(pn, BindingFlags.Static | BindingFlags.NonPublic)) : prefix;
            try { harmony.Patch(m, prefix: own); n++; }
            catch (Exception e) { Plugin.Log.Write("can't move " + m.Name + " onto the panels: " + e.Message); }
        }
        Plugin.Log.Write("panel drawing: " + n + " renderer calls moved while an app draws");

        // A panel billboard's texture is drawn from the sprites queued for it each time billboards are gathered, and gathering
        // takes the queue away. The camera feeds render the scene a second time in the same frame, so the panels' queues are
        // gone by then: the game's billboard code would dispose null and crash the renderer. Hand it an empty queue instead
        // (the panel is drawn blank in that view).
        var acquire = AccessTools.Method(typeof(VRage.Render11.Sprites.MySpritesManager), "AcquireDrawMessages");
        if (acquire != null) harmony.Patch(acquire, postfix: new HarmonyMethod(typeof(SpriteRedirect).GetMethod(nameof(AcquirePostfix), BindingFlags.Static | BindingFlags.NonPublic)));
        else Plugin.Log.Write("can't guard the panels' sprite queues: AcquireDrawMessages not found");

        // The billboard renderer draws a panel's texture while gathering billboards, which runs in a render job on a worker
        // thread with its own (deferred) context, but the game's DrawSpritesOffscreen clears and draws on the immediate context.
        // Two threads on the immediate context at once hang the GPU (device removed). So remember the job's context while it
        // gathers, and draw our panels' textures on it (the deferred-safe overload the game's LCD renderer uses).
        var gather = AccessTools.Method(typeof(MyBillboardRenderer), "GatherInternal");
        var offscreen = typeof(MyRender11).GetMethods(BindingFlags.Static | BindingFlags.Public)
            .FirstOrDefault(m => m.Name == "DrawSpritesOffscreen" && m.GetParameters().Length > 0 &&
                                 m.GetParameters()[0].ParameterType == typeof(VRage.Render11.Sprites.MySpriteMessageData));
        if (gather != null && offscreen != null)
        {
            harmony.Patch(gather,
                prefix: new HarmonyMethod(typeof(SpriteRedirect).GetMethod(nameof(GatherPrefix), BindingFlags.Static | BindingFlags.NonPublic)),
                finalizer: new HarmonyMethod(typeof(SpriteRedirect).GetMethod(nameof(GatherFinalizer), BindingFlags.Static | BindingFlags.NonPublic)));
            harmony.Patch(offscreen, prefix: new HarmonyMethod(typeof(SpriteRedirect).GetMethod(nameof(OffscreenPrefix), BindingFlags.Static | BindingFlags.NonPublic)));
            Panels = true;
            Plugin.Log.Write("panel textures are drawn on the render job's own context");
        }
        else Plugin.Log.Write("can't draw the panels safely (" + (gather == null ? "GatherInternal" : "DrawSpritesOffscreen") +
                              " not found): screens are drawn flat to your view");
    }

    /// <summary>False when the game's billboard code couldn't be patched: then the panels must not be used (they'd hang the GPU).</summary>
    public static bool Panels;

    /// <summary>The materials of camera screens' pictures: this + the screen's slot.</summary>
    public const string PicturePrefix = "ProtogenVD_pic";

    [ThreadStatic] private static VRage.Render11.RenderContext.MyRenderContext gatherRc;

    private static void GatherPrefix(VRage.Render11.RenderContext.MyRenderContext rc) => gatherRc = rc;

    private static Exception GatherFinalizer(Exception __exception)
    {
        gatherRc = null;
        return __exception;
    }

    private static bool OffscreenPrefix(VRage.Render11.Sprites.MySpriteMessageData messages, string textureName, int width, int height,
                                        ref VRage.Render11.Resources.IBorrowedRtvTexture __result)
    {
        var rc = gatherRc;
        if (rc == null || textureName == null || !textureName.StartsWith("ProtogenVD_", StringComparison.Ordinal)) return true;
        // a camera screen's picture, behind its panel: the feed's last picture (DeskCamera.ToPanel), or black until there is one
        if (textureName.StartsWith(PicturePrefix, StringComparison.Ordinal))
        {
            int.TryParse(textureName.Substring(PicturePrefix.Length), out int slot);
            var pic = DeskCamera.PanelPicture(slot);
            var size = pic?.Size ?? new Vector2I(4, 4);
            // the picture holds the display's colours (already gamma-encoded), but the billboard reads its texture as linear and
            // encodes again: read it through the sRGB view of the same bits instead, or the feed comes out washed out
            var outTex = VRage.Render11.Common.MyManagers.RwTexturesPool.BorrowRtv(textureName, size.X, size.Y,
                SRgb(pic?.Format ?? SharpDX.DXGI.Format.B8G8R8A8_UNorm));
            if (pic != null) rc.CopyResource(pic, outTex);
            else rc.ClearRtv(outTex, new SharpDX.Mathematics.Interop.RawColor4(0, 0, 0, 1));
            __result = outTex;
            return false;
        }
        const SharpDX.DXGI.Format format = SharpDX.DXGI.Format.B8G8R8A8_UNorm;
        // The game can render a frame more than once per update (render faster than the simulation, the camera feeds), but
        // a panel's sprites come once per update and the first render takes them. So each panel keeps its last picture in a
        // texture of ours: new sprites are drawn into it, a render without new sprites shows it as it was. The billboard gets a
        // per-frame copy, since it releases what it's given.
        VRage.Render11.Resources.IRtvTexture keep;
        lock (kept)
        {
            if (!kept.TryGetValue(textureName, out var k))
            {
                k = new Kept { Tex = VRage.Render11.Common.MyManagers.RwTextures.CreateRtv("ProtogenVD panel " + textureName, width, height, format) };
                rc.ClearRtv(k.Tex, default);
                kept[textureName] = k;
            }
            k.Used = Environment.TickCount;
            keep = k.Tex;
        }
        if (messages != null && messages.Messages.Count > 0) DrawSprites(rc, keep, messages);
        var tex = VRage.Render11.Common.MyManagers.RwTexturesPool.BorrowRtv(textureName, width, height, format);
        rc.CopyResource(keep, tex);
        __result = tex;
        return false;
    }

    /// <summary>
    /// The game's DrawSpritesOffscreen(rc, ...) without its one difference from the immediate-context version: that one
    /// doesn't touch the sprites' textures, so a picture loaded from a file (Damage Control's views, any app's .dds) is never
    /// kept loaded by the texture streamer and draws blank. Touching them, as the game's own LCD path does, keeps them.
    /// </summary>
    private static void DrawSprites(VRage.Render11.RenderContext.MyRenderContext rc, VRage.Render11.Resources.IRtvTexture target,
                                    VRage.Render11.Sprites.MySpriteMessageData messages)
    {
        rc.ClearRtv(target, default);
        var sprites = VRage.Render11.Common.MyManagers.SpritesManager.GetSpritesRenderer();
        try
        {
            if (!sprites.ProcessDrawSpritesQueue(messages, touchTextures: true)) return;
            var vp = new MyViewport(target.Size.X, target.Size.Y);
            var size = new Vector2(target.Size.X, target.Size.Y);
            sprites.Draw(rc, target, ref vp, ref vp, ref size, null, null);
        }
        finally { VRage.Render11.Common.MyManagers.SpritesManager.Return(sprites); }
    }

    private static SharpDX.DXGI.Format SRgb(SharpDX.DXGI.Format f) =>
        f == SharpDX.DXGI.Format.B8G8R8A8_UNorm ? SharpDX.DXGI.Format.B8G8R8A8_UNorm_SRgb
        : f == SharpDX.DXGI.Format.R8G8B8A8_UNorm ? SharpDX.DXGI.Format.R8G8B8A8_UNorm_SRgb
        : f == SharpDX.DXGI.Format.B8G8R8X8_UNorm ? SharpDX.DXGI.Format.B8G8R8X8_UNorm_SRgb : f;

    private sealed class Kept { public VRage.Render11.Resources.IRtvTexture Tex; public int Used; }

    /// <summary>Each panel material's last picture, by material name (a screen, shape and picture height).</summary>
    private static readonly Dictionary<string, Kept> kept = new Dictionary<string, Kept>();
    private static readonly List<string> stale = new List<string>();
    // from the current tick, not 0: TickCount is negative after about 25 days of uptime, and now - 0 would never pass
    private static int nextSweep = Environment.TickCount;

    /// <summary>How long a panel picture nobody draws is kept (ms): a screen resized, reshaped or switched off lets it go.</summary>
    private const int KeepFor = 5000;

    /// <summary>
    /// Render thread, once a frame: gives back the pictures of panel materials not drawn for a while (each screen uses one
    /// at a time, but a new size or shape is a new material). One in use was stamped under the same lock, so it stays.
    /// </summary>
    public static void Sweep()
    {
        int now = Environment.TickCount;
        if (now - nextSweep < 0) return;
        nextSweep = now + 1000;
        lock (kept)
        {
            if (kept.Count == 0) return;
            stale.Clear();
            foreach (var e in kept) if (now - e.Value.Used > KeepFor) stale.Add(e.Key);
            foreach (var name in stale)
            {
                var t = kept[name].Tex;
                kept.Remove(name);
                try { VRage.Render11.Common.MyManagers.RwTextures.DisposeTex(ref t); } catch (Exception e) { Plugin.Log.Throttled("panel picture cleanup failed: " + e.Message); }
            }
        }
    }

    private static void AcquirePostfix(string textureName, ref VRage.Render11.Sprites.MySpriteMessageData __result)
    {
        if (__result == null && textureName != null && textureName.StartsWith("ProtogenVD_", StringComparison.Ordinal))
            __result = VRageRender.MyObjectPoolManager.Allocate<VRage.Render11.Sprites.MySpriteMessageData>();
    }

    /// <summary>
    /// While set (game thread, the second screen recording another plugin's app), the renderer calls meant for the display
    /// are kept in this canvas instead of drawn: the window paints them.
    /// </summary>
    [ThreadStatic] public static VdCanvas Capture;

    private static void Prefix(ref string targetTexture)
    {
        if (Target != null && targetTexture == null) targetTexture = Target;
    }

    /// <summary>True: a call for the display while capturing, to be kept instead of drawn. Otherwise it moves onto a panel as Prefix does.</summary>
    private static bool Captured(ref string targetTexture)
    {
        if (targetTexture == null && Capture != null) return true;
        if (Target != null && targetTexture == null) targetTexture = Target;
        return false;
    }

    private static bool SpritePrefix(string texture, ref RectangleF destination, Color color, float rotation, ref string targetTexture)
    {
        if (!Captured(ref targetTexture)) return true;
        try { Capture.RawSprite(texture, destination, color, rotation); } catch { }
        return false;
    }

    private static bool SpriteExtPrefix(string texture, ref RectangleF destination, Color color, ref Vector2 rightVector, ref string targetTexture)
    {
        if (!Captured(ref targetTexture)) return true;
        try { Capture.RawSprite(texture, destination, color, (float)Math.Atan2(rightVector.Y, rightVector.X)); } catch { }
        return false;
    }

    private static bool AtlasPrefix(string texture, Vector2 position, Vector2 rightVector, Vector2 scale, Color color, Vector2 halfSize, ref string targetTexture)
    {
        if (!Captured(ref targetTexture)) return true;
        try { Capture.LcdSprite(texture, position, halfSize * scale, rightVector, color); } catch { }
        return false;
    }

    private static bool StringPrefix(int fontIndex, Vector2 screenCoord, Color colorMask, string text, float screenScale, ref string targetTexture)
    {
        if (!Captured(ref targetTexture)) return true;
        try { Capture.RawText(MyStringHash.TryGet(fontIndex).String ?? "White", screenCoord, colorMask, text, screenScale); } catch { }
        return false;
    }

    private static bool AlignedPrefix(int fontIndex, Vector2 screenCoord, Color colorMask, string text, float screenScale, int textureWidthinPx,
                                      MyRenderTextAlignmentEnum align, ref string targetTexture)
    {
        if (!Captured(ref targetTexture)) return true;
        try { Capture.LcdText(fontIndex, screenCoord, colorMask, text, screenScale, textureWidthinPx, align); } catch { }
        return false;
    }

    private static bool PushPrefix(Rectangle screenRectangle, ref string targetTexture)
    {
        if (!Captured(ref targetTexture)) return true;
        Capture.PushClip(new RectangleF(screenRectangle.X, screenRectangle.Y, screenRectangle.Width, screenRectangle.Height));
        return false;
    }

    private static bool PopPrefix(ref string targetTexture)
    {
        if (!Captured(ref targetTexture)) return true;
        Capture.PopClip();
        return false;
    }
}

/// <summary>
/// One thing for the second screen's window to paint (GDI+), in window pixels; plain values only, so the window's thread
/// never touches the game's types.
/// </summary>
internal struct SecondOp
{
    public const byte KindShape = 0, KindText = 1, KindClip = 2, KindUnclip = 3;
    public const byte None = 0, Square = 1, Circle = 2, Ring = 3, Triangle = 4, RightTriangle = 5;
    public byte Kind;
    /// <summary>A shape's kind (Square...).</summary>
    public byte Shape;
    /// <summary>A shape's box, turned Rot radians round its centre; text: its top-left, its width with the game's font and its line height.</summary>
    public float X, Y, W, H, Rot;
    /// <summary>Straight (not premultiplied) ARGB.</summary>
    public uint Argb;
    public string Text;
    public bool Mono;
}
