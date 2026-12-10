using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ProtogenVirtualDisplays.Api;
using Sandbox.Graphics;
using VRage;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// One app drawn flat on the HUD: where it is on the display, how big, its shape, and whether it's switched on. X and Y are
/// its top-left corner as fractions of the display's width and height; W is its width as a fraction of the display's height,
/// so a panel keeps its shape on any display.
/// </summary>
internal sealed class HudPanel
{
    public string App = "";
    public float X = 0.02f, Y = 0.1f, W = 0.3f;
    public ScreenShape Shape = ScreenShape.Classic;
    public bool On = true;

    public float Aspect => DeskLayout.ShapeW(Shape) / 3f;
    /// <summary>Its height as a fraction of the display's height.</summary>
    public float H => W / Aspect;

    public HudPanel Copy() => (HudPanel)MemberwiseClone();
}

/// <summary>
/// The HUD panels: apps drawn flat on the display whenever you sit in a seat, kept apart from the seats' virtual screens.
/// The panels are one list for every seat (VdSettings.Hud), switched on as a whole (HudOn) and one by one. Profiles are named
/// copies of the list to switch between (VdSettings.HudProfiles); the profile last loaded or saved is HudProfile.
/// </summary>
internal static class Hud
{
    /// <summary>HUD panels at most. They draw in screen slots after the virtual screens' (Desk.Slots and on).</summary>
    public const int Slots = 8;
    public const float MinW = 0.08f, MaxW = 1.2f;

    private static int cachedVersion = -1;
    private static List<HudPanel> cached = new List<HudPanel>();

    /// <summary>The panels now (don't change them: use Change).</summary>
    public static List<HudPanel> Panels
    {
        get
        {
            if (cachedVersion != VdConfig.Version) { cached = Parse(VdConfig.Current.Hud); cachedVersion = VdConfig.Version; }
            return cached;
        }
    }

    public static bool On => VdConfig.Current.HudOn;

    public static void Change(Action<List<HudPanel>> change)
    {
        var list = Panels.Select(p => p.Copy()).ToList();
        change(list);
        while (list.Count > Slots) list.RemoveAt(list.Count - 1);
        string text = Format(list);
        VdConfig.Change(s => s.Hud = text);
    }

    // ------------------------------------------------------------------ the saved text

    /// <summary>"app|x|y|w|shape|on" per panel, ';' between them (shape q, w or c).</summary>
    public static string Format(IEnumerable<HudPanel> list) =>
        string.Join(";", list.Select(p => Clean(p.App) + "|" + N(p.X) + "|" + N(p.Y) + "|" + N(p.W) + "|" +
                                          (p.Shape == ScreenShape.Square ? "q" : p.Shape == ScreenShape.Wide ? "w" : "c") + "|" + (p.On ? "1" : "0")));

    public static List<HudPanel> Parse(string text)
    {
        var list = new List<HudPanel>();
        foreach (var part in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var f = part.Split('|');
            if (f.Length < 4) continue;
            var p = new HudPanel { App = Desk.Renamed(f[0].Trim()), X = F(f[1], 0), Y = F(f[2], 0), W = F(f[3], 0.3f) };
            if (f.Length > 4) p.Shape = f[4] == "q" ? ScreenShape.Square : f[4] == "w" ? ScreenShape.Wide : ScreenShape.Classic;
            if (f.Length > 5) p.On = f[5] != "0";
            Fit(p);
            list.Add(p);
            if (list.Count >= Slots) break;
        }
        return list;
    }

    /// <summary>Keeps a panel's size in range and the whole of it on the display.</summary>
    public static void Fit(HudPanel p)
    {
        p.W = MathHelper.Clamp(p.W, MinW, MaxW);
        if (p.H > 1) p.W = p.Aspect;
        p.Y = MathHelper.Clamp(p.Y, 0, 1 - p.H);
        p.X = MathHelper.Clamp(p.X, 0, 1);
    }

    /// <summary>Keeps it on a display of this aspect (width / height): the x limit depends on the panel's width there.</summary>
    public static void FitTo(HudPanel p, float displayAspect)
    {
        Fit(p);
        float wFrac = p.W / Math.Max(0.5f, displayAspect);
        if (wFrac > 1) { p.W = displayAspect; wFrac = 1; }
        p.X = MathHelper.Clamp(p.X, 0, 1 - wFrac);
    }

    private static string N(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    private static float F(string v, float d) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && !float.IsNaN(f) ? f : d;
    private static string Clean(string s) => new string((s ?? "").Where(c => c != '|' && c != ';' && c != '~' && c != '^').ToArray()).Trim();

    // ------------------------------------------------------------------ profiles

    /// <summary>The saved profiles in order: "name~panels", '^' between them.</summary>
    public static List<(string Name, string Panels)> Profiles() => ParseProfiles(VdConfig.Current.HudProfiles);

    /// <summary>Named setups saved as "name~data", '^' between them (the HUD's and the virtual screens' profiles).</summary>
    internal static List<(string Name, string Data)> ParseProfiles(string text)
    {
        var list = new List<(string, string)>();
        foreach (var part in (text ?? "").Split(new[] { '^' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int t = part.IndexOf('~');
            if (t <= 0) continue;
            string name = part.Substring(0, t).Trim();
            if (name.Length > 0 && !list.Any(x => x.Item1.Equals(name, StringComparison.OrdinalIgnoreCase))) list.Add((name, part.Substring(t + 1)));
        }
        return list;
    }

    internal static string FormatProfiles(IEnumerable<(string Name, string Data)> list) =>
        string.Join("^", list.Select(p => p.Name + "~" + p.Data));

    /// <summary>A name that can be saved: no separators, at most 24 characters.</summary>
    public static string CleanName(string name)
    {
        var s = new string((name ?? "").Where(c => c != '~' && c != '^' && c != ';' && c != '|' && c != '=' && !char.IsControl(c)).ToArray()).Trim();
        return s.Length > 24 ? s.Substring(0, 24).Trim() : s;
    }

    /// <summary>Saves the panels now as a profile (replacing one of the same name).</summary>
    public static string Save(string name)
    {
        name = CleanName(name);
        if (name.Length == 0) return "HUD: give the profile a name.";
        var list = Profiles();
        string panels = Format(Panels);
        int at = list.FindIndex(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        bool replaced = at >= 0;
        if (replaced) list[at] = (list[at].Name, panels); else list.Add((name, panels));
        string text = FormatProfiles(list);
        string saved = replaced ? list[at].Name : name;
        VdConfig.Change(s => { s.HudProfiles = text; s.HudProfile = saved; });
        return "HUD profile \"" + saved + "\" " + (replaced ? "saved over." : "saved.");
    }

    /// <summary>Puts a profile's panels on the HUD.</summary>
    public static string Load(string name)
    {
        var p = Profiles().FirstOrDefault(x => x.Name.Equals((name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        if (p.Name == null) return "HUD: no profile called \"" + name + "\". " + ListText();
        string panels = Format(Parse(p.Panels));
        VdConfig.Change(s => { s.Hud = panels; s.HudProfile = p.Name; s.HudOn = true; });
        return "HUD profile \"" + p.Name + "\": " + Parse(panels).Count(x => x.On && x.App.Length > 0) + " panel(s) on.";
    }

    /// <summary>The next profile after the one loaded last (the first when none is).</summary>
    public static string Next()
    {
        var list = Profiles();
        if (list.Count == 0) return "HUD: no profiles saved yet. Save one on the settings window's HUD tab.";
        int at = list.FindIndex(x => x.Name.Equals(VdConfig.Current.HudProfile ?? "", StringComparison.OrdinalIgnoreCase));
        return Load(list[(at + 1) % list.Count].Name);
    }

    public static string Delete(string name)
    {
        var list = Profiles();
        int at = list.FindIndex(x => x.Name.Equals((name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        if (at < 0) return "HUD: no profile called \"" + name + "\".";
        string gone = list[at].Name;
        list.RemoveAt(at);
        string text = FormatProfiles(list);
        VdConfig.Change(s =>
        {
            s.HudProfiles = text;
            if (gone.Equals(s.HudProfile ?? "", StringComparison.OrdinalIgnoreCase)) s.HudProfile = "";
        });
        return "HUD profile \"" + gone + "\" deleted.";
    }

    public static string ListText()
    {
        var list = Profiles();
        return list.Count == 0 ? "No HUD profiles saved." : "HUD profiles: " + string.Join(", ", list.Select(x => x.Name)) + ".";
    }

    /// <summary>
    /// The seat's virtual screens as HUD panels: each placed where it is in your view looking straight ahead (the camera's
    /// field of view now), and pulled onto the display when it's off to the side.
    /// </summary>
    public static List<HudPanel> FromDesk(Desk.SeatDesk d, double vFovRad, float displayAspect)
    {
        var list = new List<HudPanel>();
        double tv = Math.Tan(Math.Max(0.2, vFovRad) / 2), th = tv * displayAspect;
        for (int i = 0; i < d.Count && list.Count < Slots; i++)
        {
            string app = i < d.Apps.Count ? d.Apps[i] : "";
            if (app.Length == 0) continue;
            var pl = d.Layout[i];
            double yaw = MathHelper.ToRadians(pl.Yaw), pitch = MathHelper.ToRadians(pl.Pitch);
            // where its centre lands on the display (0..1), and its height as a share of the display's
            double cx = 0.5 + Math.Tan(MathHelper.Clamp(yaw, -1.4, 1.4)) / th / 2, cy = 0.5 - Math.Tan(MathHelper.Clamp(pitch, -1.4, 1.4)) / tv / 2;
            double h = Math.Tan(MathHelper.ToRadians(pl.AngleH) / 2) / tv;
            var p = new HudPanel { App = app, Shape = pl.Shape, On = true, W = (float)(h * pl.Aspect) };
            p.W = MathHelper.Clamp(p.W, MinW, 0.6f);
            p.X = (float)(cx - p.W / displayAspect / 2);
            p.Y = (float)(cy - p.H / 2);
            FitTo(p, displayAspect);
            list.Add(p);
        }
        return list;
    }


    // ------------------------------------------------------------------ shared HUD areas

    /// <summary>
    /// Tells the other plugins where the HUD panels are, and hears where theirs are, so the HUD tab's preview can show them
    /// (Api/HudAreasApi.cs). Loaded for the whole game run, so the main menu's settings window sees them too.
    /// </summary>
    public static HudAreasApi Areas { get; private set; }

    public static void LoadAreas()
    {
        if (Areas != null) return;
        Areas = new HudAreasApi("Virtual Displays", MyAreas, "Virtual Displays settings (Ctrl+Alt+V), HUD tab");
        Areas.Load();
    }

    public static void UnloadAreas()
    {
        Areas?.Unload();
        Areas = null;
    }

    /// <summary>The panels with apps: "Panel n - app", where they are on the display, and whether they're drawn now.</summary>
    private static List<MyTuple<string, Vector4, bool>> MyAreas()
    {
        var list = new List<MyTuple<string, Vector4, bool>>();
        var full = MyGuiManager.GetFullscreenRectangle();
        float aspect = full.Width > 0 && full.Height > 0 ? (float)full.Width / full.Height : 16f / 9;
        var ps = Panels;
        Dictionary<string, string> names = null;
        for (int i = 0; i < ps.Count; i++)
        {
            var p = ps[i];
            if (p.App.Length == 0) continue;
            if (names == null)
            {
                names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try { foreach (var a in Desk.Apps()) names[a.Key] = a.Label; } catch { }
            }
            var fit = p.Copy();
            FitTo(fit, aspect);
            string name = "Panel " + (i + 1) + " - " + (names.TryGetValue(p.App, out var n) ? n : p.App);
            list.Add(MyTuple.Create(name, new Vector4(fit.X, fit.Y, fit.W / aspect, fit.H), On && p.On && Desk.HudShowing));
        }
        return list;
    }

    public static string Describe()
    {
        var sb = new StringBuilder("HUD ").Append(On ? "on" : "off");
        var ps = Panels;
        sb.Append(": ").Append(ps.Count(p => p.On && p.App.Length > 0)).Append(" of ").Append(ps.Count).Append(" panel(s) on");
        if (!string.IsNullOrEmpty(VdConfig.Current.HudProfile)) sb.Append(", profile \"").Append(VdConfig.Current.HudProfile).Append('"');
        return sb.Append('.').ToString();
    }
}
