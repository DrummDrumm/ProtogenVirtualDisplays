using System;
using System.Globalization;
using System.Linq;
using Sandbox.ModAPI;
using VRage.Game.Components;

namespace ProtogenVirtualDisplays;

/// <summary>Per world: the seat terminal controls and toolbar actions, the chat commands, and the links to the other plugins.</summary>
[MySessionComponentDescriptor(MyUpdateOrder.NoUpdate)]
public class VdSession : MySessionComponentBase
{
    public override void BeforeStart()
    {
        VdConfig.EnsureLoaded();
        try { Desk.Register(); } catch (Exception e) { Plugin.Log.Write("virtual screen controls failed: " + e.Message); }
        MyAPIGateway.Utilities.MessageEntered += OnMessage;
        DockingLink.Load();
        VdApi.Load();
    }

    protected override void UnloadData()
    {
        try { MyAPIGateway.Utilities.MessageEntered -= OnMessage; } catch { }
        Desk.Unregister();
        Desk.Hide();
        DeskCamera.Clear();
        TargetViewLink.Place(null);
        DockingLink.Unload();
        VdApi.Unload();
        ChatLog.Detach();
        TrueVelocity.Unload();
        StarMapSignal.Reset();
        ScreenCaches.Clear();
    }

    private static void OnMessage(string text, ref bool sendToOthers)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var t = text.Trim();
        string args;
        if (t.Equals("/vd", StringComparison.OrdinalIgnoreCase) || t.Equals("/desk", StringComparison.OrdinalIgnoreCase)) args = "";
        else if (t.StartsWith("/vd ", StringComparison.OrdinalIgnoreCase)) args = t.Substring(4);
        else if (t.StartsWith("/desk ", StringComparison.OrdinalIgnoreCase)) args = t.Substring(6);
        else return;
        sendToOthers = false;
        try { MyAPIGateway.Utilities.ShowMessage("Virtual Displays", Command(args)); }
        catch (Exception e) { Plugin.Log.Throttled("command failed: " + e.Message); }
    }

    /// <summary>
    /// /vd [on | off | key &lt;key&gt; | distance &lt;m&gt; | camfps &lt;n&gt; | camres &lt;px&gt; | dockfeed on|off |
    /// hidehud on|off | chat on|off | screen &lt;n&gt; on|off | profile ... | profiles | hud ... | reload]; "" toggles this
    /// seat's screens. Also the API's Command.
    /// </summary>
    public static string Command(string args)
    {
        var parts = (args ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string a = parts.Length > 0 ? parts[0].ToLowerInvariant() : "";
        string b = parts.Length > 1 ? string.Join(" ", parts.Skip(1)) : "";
        float.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out float f);
        switch (a)
        {
            case "": return Desk.Toggle();
            case "on": return Desk.Switch(true);
            case "off": return Desk.Switch(false);
            case "key" when b.Length > 0:
                if (HotKey.Parse(b) == null) return "Not a key: " + b + ". e.g. /vd key Ctrl+Shift+D (or none)";
                VdConfig.Change(s => s.Key = b.Equals("none", StringComparison.OrdinalIgnoreCase) ? "" : b);
                return Desk.Describe();
            case "distance" when f > 0: VdConfig.Change(s => s.Distance = Math.Max(0.4f, Math.Min(2.5f, f))); return Desk.Describe();
            case "size": return "Virtual screens: each screen's size and place are set in the settings window's Screens tab (Ctrl+Alt+V or /vd settings).";
            case "camfps" when f > 0: VdConfig.Change(s => s.CamFps = Math.Max(1, Math.Min(60, (int)f))); return Desk.Describe();
            case "camres" when f > 0: VdConfig.Change(s => s.CamRes = Math.Max(180, Math.Min(1080, (int)f))); return Desk.Describe();
            case "dockfeed" when b == "on" || b == "off": VdConfig.Change(s => s.DockFeed = b == "on"); return Desk.Describe();
            case "upright" when b == "on" || b == "off": VdConfig.Change(s => s.Upright = b == "on"); return Desk.Describe();
            case "hidehud" when b == "on" || b == "off": VdConfig.Change(s => s.HideWithGameHud = b == "on"); return Desk.Describe();
            case "chat" when b == "on" || b == "off": VdConfig.Change(s => s.ShowFilteredChat = b == "on"); return Desk.Describe();
            case "hud": return HudCommand(parts.Skip(1).ToArray());
            case "screen" when parts.Length > 1 && int.TryParse(parts[1], out int n):
            {
                var seat = Desk.Seat();
                if (seat == null) return "Virtual screens: sit in a cockpit or seat first.";
                var d = Desk.DeskFor(seat);
                if (n < 1 || n > d.Count) return "Virtual screens: this seat has " + d.Count + " screen(s).";
                string v = parts.Length > 2 ? parts[2].ToLowerInvariant() : "";
                bool on = v == "on" ? true : v == "off" ? false : !d.Shown(n - 1);
                Desk.Change(seat, x => x.Show(n - 1, on));
                return "Virtual screen " + n + (on ? " shown." : " hidden.");
            }
            case "profiles": return DeskProfiles.ListText();
            case "profile":
            {
                string sub = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
                string rest = parts.Length > 2 ? string.Join(" ", parts.Skip(2)) : "";
                if (sub == "save" && rest.Length > 0) return Desk.Seat() == null ? "Virtual screens: sit in a cockpit or seat first." : DeskProfiles.Save(Desk.Seat(), rest);
                if (sub == "delete" && rest.Length > 0) return DeskProfiles.Delete(rest);
                if (parts.Length < 2) return "/vd profile <name> | save <name> | delete <name>. " + DeskProfiles.ListText();
                if (Desk.Seat() == null) return "Virtual screens: sit in a cockpit or seat first.";
                return DeskProfiles.Load(Desk.Seat(), b);
            }
            case "reload": VdConfig.Load(); return "Settings reread from " + VdConfig.FilePath + ". " + Desk.Describe();
            default: return Desk.Describe();
        }
    }

    /// <summary>
    /// /vd hud [on | off | next | profiles | save &lt;name&gt; | delete &lt;name&gt; | panel &lt;n&gt; [on|off] | &lt;profile name&gt;];
    /// "" switches the HUD panels on or off.
    /// </summary>
    private static string HudCommand(string[] p)
    {
        string a = p.Length > 0 ? p[0].ToLowerInvariant() : "";
        string rest = p.Length > 1 ? string.Join(" ", p.Skip(1)) : "";
        switch (a)
        {
            case "": VdConfig.Change(s => s.HudOn = !s.HudOn); return Hud.Describe();
            case "on": VdConfig.Change(s => s.HudOn = true); return Hud.Describe();
            case "off": VdConfig.Change(s => s.HudOn = false); return Hud.Describe();
            case "next": return Hud.Next();
            case "profiles": return Hud.ListText();
            case "save" when rest.Length > 0: return Hud.Save(rest);
            case "delete" when rest.Length > 0: return Hud.Delete(rest);
            case "panel" when p.Length > 1 && int.TryParse(p[1], out int n):
                if (n < 1 || n > Hud.Panels.Count) return "HUD: there are " + Hud.Panels.Count + " panel(s).";
                string v = p.Length > 2 ? p[2].ToLowerInvariant() : "";
                Hud.Change(list => list[n - 1].On = v == "on" ? true : v == "off" ? false : !list[n - 1].On);
                return Hud.Describe();
            default:
                string name = string.Join(" ", p);
                return Hud.Profiles().Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ? Hud.Load(name)
                    : "/vd hud [on | off | next | profiles | save <name> | delete <name> | panel <n> on|off | <profile>]. " + Hud.Describe();
        }
    }
}
