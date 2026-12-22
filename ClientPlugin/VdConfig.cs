using System;
using System.Globalization;
using System.IO;
using System.Text;
using VRage.FileSystem;

namespace ProtogenVirtualDisplays;

/// <summary>The settings (this PC only).</summary>
internal sealed class VdSettings
{
    /// <summary>The key that switches the seat's virtual screens on and off ("" = none; the toolbar action and /vd still work).</summary>
    public string Key = "Ctrl+Shift+D";
    /// <summary>"" = no clicking. The key held for the mouse cursor is shared by the Protogen plugins (SharedCursor).</summary>
    public string CursorKeys = "Ctrl+Alt";
    /// <summary>The apps on screens 1-6 ("" = no screen) for seats you haven't set yourself.</summary>
    public string Apps = "dock.view,cam.dock,targetview.pip";
    /// <summary>The default layout (seats not set yet): "x.y.k.s" per screen, see DeskLayout. Empty: the Sides one.</summary>
    public string Layout = "";
    /// <summary>The default desk's screens switched off one by one (bit i = screen i).</summary>
    public int Hidden;
    /// <summary>Saved virtual screen setups ("name~desk", '^' between; the desk as Desk.FormatOne writes it).</summary>
    public string DeskProfiles = "";
    /// <summary>Each seat's own desk: "id:count:c|s:app,app,...:distance:on:opacity", space separated.</summary>
    public string Seats = "";
    /// <summary>How far the screens hang from your eyes, and how wide they are (metres).</summary>
    public float Distance = 0.8f, Size = 0.42f;
    /// <summary>Camera feeds: pictures a second (all feeds share one render a frame) and the largest picture height in pixels.</summary>
    public int CamFps = 20, CamRes = 540;
    /// <summary>The Docking Assist on a virtual screen shows the live dock camera picture in its view box.</summary>
    public bool DockFeed = true;
    /// <summary>Camera block pictures are rolled so the seat's up is up in them.</summary>
    public bool Upright = true;
    /// <summary>Hide the virtual screens with the game's HUD (Tab).</summary>
    public bool HideWithGameHud;
    /// <summary>The Comms screen also shows chat that a chat filter plugin hid from the game's chat. Off by default.</summary>
    public bool ShowFilteredChat;
    /// <summary>The HUD panels are drawn (whenever you sit in a seat), and the panels themselves: see Hud.Format.</summary>
    public bool HudOn;
    public string Hud = "";
    /// <summary>Saved HUD setups ("name~panels", '^' between) and the one loaded or saved last.</summary>
    public string HudProfiles = "", HudProfile = "";
    /// <summary>
    /// The old HUD Background slider, 0 (none) to 100 (opaque) %. Only read, to migrate older settings files: a value under
    /// 50 turns on HudTransparent. Neither drawn nor saved any more, so the key leaves the file at its next save.
    /// </summary>
    public int HudOpacity = 80;
    /// <summary>HUD panels with no backing and no dark boxes: only the apps' lines, text and bright marks (replaces HudOpacity).</summary>
    public bool HudTransparent;
    /// <summary>The thin frame round each screen (DeskFrame) and HUD panel (HudFrame): a key of <see cref="Frames"/>.</summary>
    public string DeskFrame = "theme", HudFrame = "theme";
    /// <summary>
    /// The second screen: a window on another monitor with screens of its own (SecondScreen). On, its screens (as Hud.Format
    /// writes them: X and Y fractions of the window, W a fraction of its height), the monitor picked ("" = automatic: the
    /// first that isn't the main one), its share of the monitor beside the 3D Star Map (percent), whether it fills its place
    /// without a border (else a normal window you move), and the frame round each screen.
    /// </summary>
    public bool SecondOn;
    public string Second = "", SecondMonitor = "", SecondFrame = "theme";
    public int SecondShare = 40;
    public bool SecondFill = true;

    public VdSettings Copy() => (VdSettings)MemberwiseClone();
}

/// <summary>
/// Loads and saves the settings file, %AppData%\SpaceEngineers\Storage\ProtogenVirtualDisplays\VirtualDisplays.ini.
/// </summary>
internal static class VdConfig
{
    public const string FileName = "VirtualDisplays.ini";
    private static VdSettings current;
    public static int Version { get; private set; }

    public static VdSettings Current
    {
        get { if (current == null) Load(); return current; }
    }

    private static string StorageRoot => Path.Combine(MyFileSystem.UserDataPath, "Storage");

    public static string Folder => Path.Combine(StorageRoot, "ProtogenVirtualDisplays");
    public static string FilePath => Path.Combine(Folder, FileName);

    public static void EnsureLoaded() { if (current == null) Load(); }

    /// <summary>(Re)reads the file; with none yet, writes one with the defaults.</summary>
    public static void Load()
    {
        var s = new VdSettings();
        try
        {
            if (File.Exists(FilePath)) Parse(s, File.ReadAllText(FilePath));
            else
            {
                current = s;
                Save();
            }
        }
        catch (Exception e) { Plugin.Log.Write("settings failed to load, using defaults: " + e.Message); }
        current = s;
        Version++;
    }

    /// <summary>While the settings window is open: changes apply at once but are written when it closes (Flush).</summary>
    public static bool Hold;
    private static bool dirty;

    public static void Change(Action<VdSettings> change)
    {
        var s = Current.Copy();
        change(s);
        current = s;
        Version++;
        Save();
    }

    /// <summary>Every setting back to its default; each seat's own screens and the HUD (panels and profiles) are kept.</summary>
    public static void ResetDefaults()
    {
        var c = Current;
        current = new VdSettings { Seats = c.Seats, DeskProfiles = c.DeskProfiles, HudOn = c.HudOn, Hud = c.Hud, HudProfiles = c.HudProfiles, HudProfile = c.HudProfile, HudOpacity = c.HudOpacity, HudTransparent = c.HudTransparent, HudFrame = c.HudFrame,
            SecondOn = c.SecondOn, Second = c.Second, SecondMonitor = c.SecondMonitor, SecondShare = c.SecondShare, SecondFill = c.SecondFill, SecondFrame = c.SecondFrame };
        Version++;
        Save();
    }

    /// <summary>Writes the file if a change was held back (the settings window closing).</summary>
    public static void Flush()
    {
        if (!dirty || current == null) return;
        bool hold = Hold;
        Hold = false;
        Save();
        Hold = hold;
    }

    private static void Save()
    {
        if (Hold) { dirty = true; return; }
        dirty = false;
        try
        {
            var s = current;
            var sb = new StringBuilder();
            sb.AppendLine("; Protogen Systems - Virtual Displays (this PC only). /vd reload rereads this file.");
            sb.AppendLine("[VirtualDisplays]");
            W(sb, "Key", s.Key);
            W(sb, "CursorKeys", s.CursorKeys);
            W(sb, "Apps", s.Apps);
            W(sb, "Layout", s.Layout);
            W(sb, "Hidden", s.Hidden.ToString(CultureInfo.InvariantCulture));
            W(sb, "DeskProfiles", s.DeskProfiles);
            W(sb, "Seats", s.Seats);
            W(sb, "Distance", s.Distance.ToString("0.###", CultureInfo.InvariantCulture));
            W(sb, "Size", s.Size.ToString("0.###", CultureInfo.InvariantCulture));
            W(sb, "CamFps", s.CamFps.ToString(CultureInfo.InvariantCulture));
            W(sb, "CamRes", s.CamRes.ToString(CultureInfo.InvariantCulture));
            W(sb, "DockFeed", s.DockFeed ? "true" : "false");
            W(sb, "Upright", s.Upright ? "true" : "false");
            W(sb, "HideWithGameHud", s.HideWithGameHud ? "true" : "false");
            W(sb, "ShowFilteredChat", s.ShowFilteredChat ? "true" : "false");
            W(sb, "HudOn", s.HudOn ? "true" : "false");
            W(sb, "Hud", s.Hud);
            W(sb, "HudTransparent", s.HudTransparent ? "true" : "false");
            W(sb, "HudFrame", s.HudFrame);
            W(sb, "DeskFrame", s.DeskFrame);
            W(sb, "HudProfile", s.HudProfile);
            W(sb, "HudProfiles", s.HudProfiles);
            W(sb, "SecondOn", s.SecondOn ? "true" : "false");
            W(sb, "Second", s.Second);
            W(sb, "SecondMonitor", s.SecondMonitor);
            W(sb, "SecondShare", s.SecondShare.ToString(CultureInfo.InvariantCulture));
            W(sb, "SecondFill", s.SecondFill ? "true" : "false");
            W(sb, "SecondFrame", s.SecondFrame);
            Directory.CreateDirectory(Folder);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, sb.ToString());
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
        }
        catch (Exception e) { Plugin.Log.Throttled("settings failed to save: " + e.Message); }
    }

    private static void W(StringBuilder sb, string k, string v) => sb.Append(k).Append('=').AppendLine((v ?? "").Replace("\r", "").Replace("\n", " "));

    /// <summary>Reads "Key=Value" lines (any section). Returns how many it knew.</summary>
    internal static int Parse(VdSettings s, string text)
    {
        int n = 0;
        foreach (var raw in (text ?? "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
            switch (k.ToLowerInvariant())
            {
                case "key": s.Key = v; break;
                case "cursorkeys": s.CursorKeys = v; break;
                case "apps": s.Apps = v; break;
                case "layout": s.Layout = v; break;
                case "hidden": s.Hidden = (int)F(v, 0); break;
                case "deskprofiles": s.DeskProfiles = v; break;
                case "seats": s.Seats = v; break;
                case "distance": s.Distance = Clamp(F(v, s.Distance), 0.4f, 2.5f); break;
                case "size": s.Size = Clamp(F(v, s.Size), 0.1f, 1.2f); break;
                case "camfps": s.CamFps = (int)Clamp(F(v, s.CamFps), 1, 60); break;
                case "camres": s.CamRes = (int)Clamp(F(v, s.CamRes), 180, 1080); break;
                case "dockfeed": s.DockFeed = B(v, s.DockFeed); break;
                case "upright": s.Upright = B(v, s.Upright); break;
                case "hidewithgamehud": s.HideWithGameHud = B(v, s.HideWithGameHud); break;
                case "showfilteredchat": s.ShowFilteredChat = B(v, s.ShowFilteredChat); break;
                case "hudon": s.HudOn = B(v, s.HudOn); break;
                case "hud": s.Hud = v; break;
                case "hudopacity": s.HudOpacity = (int)Clamp(F(v, s.HudOpacity), 0, 100); s.HudTransparent = s.HudOpacity < 50; break; // the old slider
                case "hudtransparent": s.HudTransparent = B(v, s.HudTransparent); break;
                case "hudframe": s.HudFrame = Frames.Has(v) ? v.ToLowerInvariant() : "theme"; break;
                case "deskframe": s.DeskFrame = Frames.Has(v) ? v.ToLowerInvariant() : "theme"; break;
                case "hudprofile": s.HudProfile = v; break;
                case "hudprofiles": s.HudProfiles = v; break;
                case "secondon": s.SecondOn = B(v, s.SecondOn); break;
                case "second": s.Second = v; break;
                case "secondmonitor": s.SecondMonitor = v; break;
                case "secondshare": s.SecondShare = (int)Clamp(F(v, s.SecondShare), 10, 70); break;
                case "secondfill": s.SecondFill = B(v, s.SecondFill); break;
                case "secondframe": s.SecondFrame = Frames.Has(v) ? v.ToLowerInvariant() : "theme"; break;
                default: continue;
            }
            n++;
        }
        return n;
    }

    private static float Clamp(float v, float lo, float hi) => Math.Max(lo, Math.Min(hi, v));
    private static float F(string v, float d) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : d;
    private static bool B(string v, bool d) => v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1" ? true :
                                               v.Equals("false", StringComparison.OrdinalIgnoreCase) || v == "0" ? false : d;
}

/// <summary>The frame round a screen or HUD panel: the theme's dim edge, none, or a colour of the player's.</summary>
internal static class Frames
{
    public static readonly string[] Keys = { "theme", "off", "white", "grey", "accent", "amber", "green", "cyan", "blue", "red" };
    public static readonly string[] Names = { "Theme (dim)", "No frame", "White", "Grey", "Theme colour", "Amber", "Green", "Cyan", "Blue", "Red" };

    public static bool Has(string key) => System.Array.IndexOf(Keys, (key ?? "").ToLowerInvariant()) >= 0;

    public static int IndexOf(string key) => System.Math.Max(0, System.Array.IndexOf(Keys, (key ?? "").ToLowerInvariant()));

    /// <summary>The frame's colour, or null for none.</summary>
    public static VRageMath.Color? Color(string key)
    {
        switch ((key ?? "").ToLowerInvariant())
        {
            case "off": return null;
            case "white": return new VRageMath.Color(235, 235, 235);
            case "grey": return new VRageMath.Color(130, 135, 140);
            case "accent": return VdTheme.Main;
            case "amber": return new VRageMath.Color(255, 176, 40);
            case "green": return new VRageMath.Color(80, 220, 110);
            case "cyan": return new VRageMath.Color(70, 214, 236);
            case "blue": return new VRageMath.Color(60, 140, 255);
            case "red": return new VRageMath.Color(235, 70, 60);
            default: return VdTheme.Dim;
        }
    }
}
