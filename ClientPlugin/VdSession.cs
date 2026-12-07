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
    /// hidehud on|off | chat on|off | reload]; "" toggles this seat's screens. Also the API's Command.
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
            case "size": return "Virtual screens: each screen's size and place are set in the settings window's Layout tab (Ctrl+Alt+V or /vd settings).";
            case "camfps" when f > 0: VdConfig.Change(s => s.CamFps = Math.Max(1, Math.Min(60, (int)f))); return Desk.Describe();
            case "camres" when f > 0: VdConfig.Change(s => s.CamRes = Math.Max(180, Math.Min(1080, (int)f))); return Desk.Describe();
            case "dockfeed" when b == "on" || b == "off": VdConfig.Change(s => s.DockFeed = b == "on"); return Desk.Describe();
            case "upright" when b == "on" || b == "off": VdConfig.Change(s => s.Upright = b == "on"); return Desk.Describe();
            case "hidehud" when b == "on" || b == "off": VdConfig.Change(s => s.HideWithGameHud = b == "on"); return Desk.Describe();
            case "chat" when b == "on" || b == "off": VdConfig.Change(s => s.ShowFilteredChat = b == "on"); return Desk.Describe();
            case "reload": VdConfig.Load(); return "Settings reread from " + VdConfig.FilePath + ". " + Desk.Describe();
            default: return Desk.Describe();
        }
    }
}
