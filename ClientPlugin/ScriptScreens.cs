using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using Sandbox.Definitions;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Blocks;
using Sandbox.Game.Entities.Cube;
using VRage.Game;
using VRage.Game.Definitions;
using VRage.Game.GUI.TextPanel;
using VRage.Utils;
using VRageMath;
using VRageRender.Messages;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Screens that show what scripts (and anything else) put on the ship's blocks:
/// a block tagged "[VD]" or "[VD:Title]" in its name has its own screens mirrored ("scr." keys), and a "[VD:Title]" section in
/// any block's Custom Data is shown as text ("txt." keys). Keys carry the title, not the block, so a desk keeps working on
/// another ship that uses the same tags. Read only and on this PC: nothing is written to the blocks or sent.
/// </summary>
internal static class ScriptScreens
{
    private const string ScreenPrefix = "scr.", TextPrefix = "txt.";
    private const int MaxTitle = 40, MaxLines = 60, MaxColumns = 120;

    public static bool Is(string key) => key != null &&
        (key.StartsWith(ScreenPrefix, StringComparison.OrdinalIgnoreCase) || key.StartsWith(TextPrefix, StringComparison.OrdinalIgnoreCase));

    internal sealed class Entry
    {
        public string Key, Title;
        public MyTerminalBlock Block;
        /// <summary>The screen of the block that's mirrored; -1 for a Custom Data text.</summary>
        public int Surface = -1;
    }

    internal static readonly Dictionary<long, (double At, List<Entry> List)> cache = new Dictionary<long, (double, List<Entry>)>();

    private static readonly AccessTools.FieldRef<MyTextPanelComponent, List<MySprite>> scriptLayers =
        AccessTools.FieldRefAccess<MyTextPanelComponent, List<MySprite>>("m_renderLayers");

    // ------------------------------------------------------------------ what the ship offers

    /// <summary>The tagged screens and texts of the ship (and anything on it by rotors and pistons), looked up about once a second.</summary>
    private static List<Entry> Scan(MyCubeGrid grid)
    {
        if (grid == null) return new List<Entry>();
        double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        if (cache.TryGetValue(grid.EntityId, out var hit) && now - hit.At < 1) return hit.List;
        var list = new List<Entry>();
        try
        {
            var blocks = new List<MyTerminalBlock>();
            foreach (var g in MyCubeGridGroups.Static.Logical.GetGroup(grid)?.Nodes.Select(n => n.NodeData) ?? new[] { grid })
                foreach (var b in g.GetFatBlocks().OfType<MyTerminalBlock>())
                    if (!b.Closed && b.HasLocalPlayerAccess()) blocks.Add(b);
            // the same order every time, so two blocks with one title keep their numbers
            blocks.Sort((a, b) =>
            {
                int byName = string.Compare(a.CustomName?.ToString(), b.CustomName?.ToString(), StringComparison.OrdinalIgnoreCase);
                return byName != 0 ? byName : a.EntityId.CompareTo(b.EntityId);
            });
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var b in blocks)
            {
                string name = b.CustomName?.ToString() ?? "";
                if (FindTag(name, 0, out int start, out int end, out string tagged) && SurfaceCount(b) > 0)
                {
                    string title = tagged.Length > 0 ? tagged : (name.Remove(start, end - start)).Trim();
                    title = Unique(Clean(title.Length > 0 ? title : name), taken);
                    int n = SurfaceCount(b);
                    for (int i = 0; i < n; i++)
                    {
                        // a block with several screens: the first, and every other one that's set to show something
                        var s = Surface(b, i);
                        if (s == null || (i > 0 && s.ContentType == ContentType.NONE)) continue;
                        list.Add(new Entry
                        {
                            Key = ScreenPrefix + Uri.EscapeDataString(title) + (i > 0 ? "*" + i : ""),
                            Title = i > 0 ? title + " (screen " + (i + 1) + ")" : title,
                            Block = b, Surface = i
                        });
                    }
                }
                string data = b.CustomData;
                if (string.IsNullOrEmpty(data) || data.IndexOf("[VD", StringComparison.OrdinalIgnoreCase) < 0) continue;
                foreach (var (title, _) in Sections(data, name))
                {
                    string key = TextPrefix + Uri.EscapeDataString(title);
                    if (!list.Any(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase)))
                        list.Add(new Entry { Key = key, Title = title, Block = b });
                }
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("script screen list failed: " + e.Message); }
        cache[grid.EntityId] = (now, list);
        return list;
    }

    public static IEnumerable<(string Key, string Label, string Tip)> Apps(MyCubeGrid grid)
    {
        foreach (var e in Scan(grid))
            yield return (e.Key, Label(e.Surface >= 0 ? "SCRIPT" : "TEXT", e.Title),
                e.Surface >= 0
                    ? "A copy of a screen of \"" + e.Block.CustomName + "\" (tagged [VD] in its name): what a script, an in-game app or its text shows there"
                    : "The text under [VD:...] in the Custom Data of \"" + e.Block.CustomName + "\"");
    }

    private static string Label(string kind, string title) => kind + " - " + title;

    /// <summary>The app's name from its key alone, for a ship that doesn't have it.</summary>
    public static string NameOf(string key)
    {
        string body = key.Substring(ScreenPrefix.Length);
        int screen = 0, at = body.LastIndexOf('*');
        if (at >= 0 && int.TryParse(body.Substring(at + 1), out screen)) body = body.Substring(0, at);
        try { body = Uri.UnescapeDataString(body); } catch { }
        return Label(key.StartsWith(ScreenPrefix, StringComparison.OrdinalIgnoreCase) ? "SCRIPT" : "TEXT", body)
               + (screen > 0 ? " (screen " + (screen + 1) + ")" : "");
    }

    // ------------------------------------------------------------------ tags

    /// <summary>The next "[VD]" or "[VD:title]" in the text from "from": its span and title ("" for none).</summary>
    private static bool FindTag(string text, int from, out int start, out int end, out string title)
    {
        start = end = 0; title = "";
        while (from < text.Length && (start = text.IndexOf("[VD", from, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            int at = start + 3;
            int close = at < text.Length ? text.IndexOf(']', at) : -1;
            if (close < 0) return false;
            if (close == at) { end = close + 1; return true; }
            if (text[at] == ':') { title = text.Substring(at + 1, close - at - 1).Trim(); end = close + 1; return true; }
            from = at;   // something else starting the same way, e.g. [VDS]
        }
        return false;
    }

    /// <summary>
    /// The texts in a block's Custom Data: after a line "[VD]" or "[VD:Title]", up to "[/VD]", the next "[section]" line or the end.
    /// </summary>
    private static IEnumerable<(string Title, List<string> Lines)> Sections(string data, string blockName)
    {
        var lines = data.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string head = lines[i].Trim();
            if (!FindTag(head, 0, out int start, out int end, out string title) || start != 0 || end != head.Length) continue;
            if (title.Length == 0) title = blockName;
            var body = new List<string>();
            for (int j = i + 1; j < lines.Length && body.Count < MaxLines; j++)
            {
                string t = lines[j].Trim();
                if (t.Length > 2 && t[0] == '[' && t[t.Length - 1] == ']' && t.IndexOf(']') == t.Length - 1) break;
                body.Add(lines[j].Length > MaxColumns ? lines[j].Substring(0, MaxColumns) : lines[j].TrimEnd());
            }
            while (body.Count > 0 && body[body.Count - 1].Length == 0) body.RemoveAt(body.Count - 1);
            yield return (Clean(title), body);
        }
    }

    private static string Clean(string title)
    {
        title = new string((title ?? "").Where(ch => !char.IsControl(ch)).ToArray()).Trim();
        return title.Length > MaxTitle ? title.Substring(0, MaxTitle).Trim() : title.Length > 0 ? title : "Screen";
    }

    private static string Unique(string title, HashSet<string> taken)
    {
        string t = title;
        for (int i = 2; !taken.Add(t); i++) t = title + " " + i;
        return t;
    }

    // ------------------------------------------------------------------ a block's screens

    private static int SurfaceCount(MyTerminalBlock b) =>
        b is MyTextPanel ? 1 : (b as Sandbox.ModAPI.Ingame.IMyTextSurfaceProvider)?.SurfaceCount ?? 0;

    private static MyTextPanelComponent Surface(MyTerminalBlock b, int index)
    {
        try
        {
            if (b is MyTextPanel panel) return panel.PanelComponent;
            return (b as Sandbox.ModAPI.Ingame.IMyTextSurfaceProvider)?.GetSurface(index) as MyTextPanelComponent;
        }
        catch { return null; } // a block without that screen
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>Draws the screen or text for a seat, W x H pixels, with its background at the screens' opacity.</summary>
    public static void Draw(VdCanvas c, MyCockpit seat, string key, float W, float H, float opacity)
    {
        var entry = Scan(seat?.CubeGrid).FirstOrDefault(e => e.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (entry == null || entry.Block.Closed)
        {
            Notice(c, W, H, opacity, NameOf(key), key.StartsWith(TextPrefix, StringComparison.OrdinalIgnoreCase)
                ? "No [VD:...] text with this title on this ship" : "No block tagged with this title on this ship");
            return;
        }
        string name = Label(entry.Surface >= 0 ? "SCRIPT" : "TEXT", entry.Title);
        try
        {
            if (entry.Surface < 0) DrawText(c, entry, W, H, opacity);
            else if (!entry.Block.IsWorking) Notice(c, W, H, opacity, name, "The block is off");
            else DrawSurface(c, entry, name, W, H, opacity);
        }
        catch (Exception e)
        {
            Plugin.Log.Throttled("script screen draw failed: " + e.Message);
            Notice(c, W, H, opacity, name, "Can't show this screen");
        }
    }

    private static void Backing(VdCanvas c, float W, float H, Color color, float opacity)
    {
        if (opacity > 0) c.Rect(0, 0, W, H, new Color(color.R, color.G, color.B, (int)Math.Round(opacity * 255)));
    }

    private static void Notice(VdCanvas c, float W, float H, float opacity, string title, string message)
    {
        Backing(c, W, H, VdTheme.Background, opacity);
        float px = Math.Max(10, H / 14);
        c.Text(title.ToUpperInvariant(), W / 2, H / 2 - px * 1.4f, px, VdTheme.Main, Align.Center, false);
        c.Text(message, W / 2, H / 2 + px * 0.2f, px * 0.75f, VdTheme.Dim, Align.Center, false);
    }

    /// <summary>A Custom Data text, in the monospace font (so a script's columns line up), as large as fits.</summary>
    private static void DrawText(VdCanvas c, Entry entry, float W, float H, float opacity)
    {
        var found = Sections(entry.Block.CustomData ?? "", entry.Block.CustomName?.ToString() ?? "")
            .FirstOrDefault(s => s.Title.Equals(entry.Title, StringComparison.OrdinalIgnoreCase));
        if (found.Lines == null) { Notice(c, W, H, opacity, Label("TEXT", entry.Title), "The text is gone from Custom Data"); return; }
        Backing(c, W, H, VdTheme.Background, opacity);
        float pad = Math.Max(6, H / 30), head = Math.Max(10, H / 14);
        c.Text(entry.Title.ToUpperInvariant(), pad, pad, head, VdTheme.Main, Align.Left, false);
        c.Rect(pad, pad + head * 1.15f, W - 2 * pad, Math.Max(1, H / 300), VdTheme.Dim);
        float top = pad + head * 1.4f;
        int rows = Math.Max(6, found.Lines.Count), columns = Math.Max(16, found.Lines.Count > 0 ? found.Lines.Max(l => l.Length) : 0);
        float px = Math.Min((H - top - pad) / rows, (W - 2 * pad) / (columns * 0.62f));
        px = Math.Max(6, Math.Min(px, H / 10));
        for (int i = 0; i < found.Lines.Count && top + i * px < H - px; i++)
            if (found.Lines[i].Length > 0) c.Text(found.Lines[i], pad, top + i * px, px, VdTheme.Text, Align.Left, true);
    }

    /// <summary>
    /// The block's screen as the game draws it (MyRenderComponentScreenAreas.RenderSpritesToTexture), fitted into ours with
    /// its own shape: the surface's sprites for a script, or its image and text.
    /// </summary>
    private static void DrawSurface(VdCanvas c, Entry entry, string name, float W, float H, float opacity)
    {
        var s = Surface(entry.Block, entry.Surface);
        if (s == null) { Notice(c, W, H, opacity, name, "The block has no such screen"); return; }
        Vector2 texture = s.TextureSize, visible = s.SurfaceSize;
        if (visible.X < 1 || visible.Y < 1) { Notice(c, W, H, opacity, name, "The screen has no size"); return; }

        IReadOnlyList<MySprite> sprites;
        Color background;
        if (s.ContentType == ContentType.SCRIPT) { sprites = scriptLayers(s); background = s.ScriptBackgroundColor; }
        else if (s.ContentType == ContentType.TEXT_AND_IMAGE) { sprites = TextAndImage(s, texture, visible); background = s.BackgroundColor; }
        else { Notice(c, W, H, opacity, name, "The screen's Content is set to No Content"); return; }

        Backing(c, W, H, background, opacity);
        // a script that isn't running here yet (the game runs its own apps for screens near you) leaves nothing to copy
        if (sprites.Count == 0 && s.ContentType == ContentType.SCRIPT)
        {
            float px = Math.Max(10, H / 18);
            c.Text("Waiting for " + name + " to draw", W / 2, H / 2 - px / 2, px, VdTheme.Dim, Align.Center, false);
            return;
        }

        float scale = Math.Min(W / visible.X, H / visible.Y);
        var view = new RectangleF((W - visible.X * scale) / 2, (H - visible.Y * scale) / 2, visible.X * scale, visible.Y * scale);
        // from the sprites' coordinates (the texture's) to ours
        Vector2 offset = view.Position - (texture - visible) / 2 * scale;

        c.PushClip(view);
        bool clipped = false;
        for (int i = 0; i < sprites.Count; i++)
        {
            var sprite = sprites[i];
            Vector2 size = sprite.Size ?? texture;
            Vector2 at = sprite.Position ?? texture / 2;
            Color color = sprite.Color ?? Color.White;
            switch (sprite.Type)
            {
                case SpriteType.TEXTURE:
                {
                    if (string.IsNullOrEmpty(sprite.Data)) break;
                    var def = MyDefinitionManager.Static.GetDefinition<MyLCDTextureDefinition>(MyStringHash.GetOrCompute(sprite.Data));
                    string file = def?.SpritePath ?? def?.TexturePath;
                    if (file == null) break;
                    if (sprite.Alignment == TextAlignment.LEFT) at.X += size.X * 0.5f;
                    else if (sprite.Alignment == TextAlignment.RIGHT) at.X -= size.X * 0.5f;
                    float turn = sprite.RotationOrScale;
                    var right = Math.Abs(turn) > 1e-5f ? new Vector2((float)Math.Cos(turn), (float)Math.Sin(turn)) : new Vector2(1, 0);
                    c.LcdSprite(file, offset + at * scale, size / 2 * scale, right, color);
                    break;
                }
                case SpriteType.TEXT:
                {
                    if (string.IsNullOrEmpty(sprite.Data)) break;
                    if (sprite.Alignment == TextAlignment.RIGHT) at.X -= size.X;
                    else if (sprite.Alignment == TextAlignment.CENTER) at.X -= size.X * 0.5f;
                    var font = MyDefinitionManager.Static.GetDefinition<MyFontDefinition>(MyStringHash.GetOrCompute(sprite.FontId));
                    c.LcdText((int)(font?.Id.SubtypeId ?? MyStringHash.GetOrCompute("Debug")), offset + at * scale, color, sprite.Data,
                              sprite.RotationOrScale * scale, (int)Math.Round(size.X * scale), (MyRenderTextAlignmentEnum)sprite.Alignment);
                    break;
                }
                case SpriteType.CLIP_RECT:
                    if (clipped) { c.PopClip(); clipped = false; }
                    if (sprite.Position.HasValue && sprite.Size.HasValue)
                    {
                        c.PushClip(new RectangleF(offset + at * scale, size * scale));
                        clipped = true;
                    }
                    break;
            }
        }
        if (clipped) c.PopClip();
        c.PopClip();
    }

    /// <summary>A text-and-image screen as sprites, laid out as the game does (MyTextPanelComponent.UpdateRenderTexture).</summary>
    private static List<MySprite> TextAndImage(MyTextPanelComponent s, Vector2 texture, Vector2 visible)
    {
        var list = new List<MySprite>();
        Vector2 middle = texture * 0.5f, area = visible;
        if (s.SelectedTexturesToDraw.Count > 0)
        {
            // a slideshow shows the image the block is on
            int at = Math.Max(0, Math.Min(s.SelectedTexturesToDraw.Count - 1, currentImage(s)));
            var size = area;
            if (s.PreserveAspectRatio) size = new Vector2(Math.Min(visible.X, visible.Y));
            list.Add(MySprite.CreateSprite(s.SelectedTexturesToDraw[at].Id.SubtypeName, middle, size));
        }
        string text = s.Text;
        if (!string.IsNullOrEmpty(text))
        {
            var sprite = MySprite.CreateText(text, s.Font.SubtypeName, s.FontColor, s.FontSize * Math.Min(texture.X, texture.Y) / 512f, s.Alignment);
            area *= Vector2.One - new Vector2(s.TextPadding * 0.02f);
            if (s.Alignment == TextAlignment.LEFT) sprite.Position = middle - area * 0.5f;
            else if (s.Alignment == TextAlignment.RIGHT) sprite.Position = middle + new Vector2(area.X * 0.5f, -area.Y * 0.5f);
            else sprite.Position = middle - new Vector2(0, area.Y * 0.5f);
            list.Add(sprite);
        }
        return list;
    }

    private static readonly AccessTools.FieldRef<MyTextPanelComponent, int> currentImage =
        AccessTools.FieldRefAccess<MyTextPanelComponent, int>("m_currentSelectedTexture");
}
