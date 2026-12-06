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

    /// <summary>Every setting back to its default; each seat's own screens are kept.</summary>
    public static void ResetDefaults()
    {
        string seats = Current.Seats;
        current = new VdSettings { Seats = seats };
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
            W(sb, "Seats", s.Seats);
            W(sb, "Distance", s.Distance.ToString("0.###", CultureInfo.InvariantCulture));
            W(sb, "Size", s.Size.ToString("0.###", CultureInfo.InvariantCulture));
            W(sb, "CamFps", s.CamFps.ToString(CultureInfo.InvariantCulture));
            W(sb, "CamRes", s.CamRes.ToString(CultureInfo.InvariantCulture));
            W(sb, "DockFeed", s.DockFeed ? "true" : "false");
            W(sb, "Upright", s.Upright ? "true" : "false");
            W(sb, "HideWithGameHud", s.HideWithGameHud ? "true" : "false");
            W(sb, "ShowFilteredChat", s.ShowFilteredChat ? "true" : "false");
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
                case "seats": s.Seats = v; break;
                case "distance": s.Distance = Clamp(F(v, s.Distance), 0.4f, 2.5f); break;
                case "size": s.Size = Clamp(F(v, s.Size), 0.1f, 1.2f); break;
                case "camfps": s.CamFps = (int)Clamp(F(v, s.CamFps), 1, 60); break;
                case "camres": s.CamRes = (int)Clamp(F(v, s.CamRes), 180, 1080); break;
                case "dockfeed": s.DockFeed = B(v, s.DockFeed); break;
                case "upright": s.Upright = B(v, s.Upright); break;
                case "hidewithgamehud": s.HideWithGameHud = B(v, s.HideWithGameHud); break;
                case "showfilteredchat": s.ShowFilteredChat = B(v, s.ShowFilteredChat); break;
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
