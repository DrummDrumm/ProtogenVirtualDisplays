using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage;
using VRage.Game.ModAPI;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The API for other plugins and mods, over the game's mod messages. On load, and whenever someone sends
/// <see cref="Request"/> on <see cref="Channel"/>, this sends a Dictionary&lt;string, Delegate&gt; on the same channel.
/// Only types a mod may use cross over. The ready-made client is Api/VirtualDisplaysApi.cs.
///
/// App providers (other plugins and mods) add their apps with AddApps: they're listed in every seat's
/// App list, and drawn by the provider into the screen's rect each frame.
/// </summary>
internal static class VdApi
{
    public const long Channel = 0x50524F544F564453;
    public const string Request = "ProtogenVirtualDisplays.Request";
    public const int Version = 1;

    internal sealed class Provider
    {
        public string Name;
        public Func<IMyCubeBlock, List<MyTuple<string, string, string>>> Apps;
        public Func<IMyCubeBlock, string, int, Vector4, float, bool> Draw;
    }

    /// <summary>The app providers, in the order they came.</summary>
    public static readonly List<Provider> Providers = new List<Provider>();

    /// <summary>
    /// A plugin that draws the overlay on camera block feeds (Protogen Systems Camera Overlays): (camera, caption, rect,
    /// fov in radians) -> drawn. Null: this plugin's own frame corners and crosshair.
    /// </summary>
    public static Func<Sandbox.ModAPI.IMyCameraBlock, string, Vector4, float, bool> CameraOverlay;
    public static string CameraOverlayName;

    /// <summary>A plugin that draws over the target camera's picture on a panel: (picture rect) -> drawn.</summary>
    public static Func<Vector4, bool> TargetOverlay;
    public static string TargetOverlayName;

    /// <summary>
    /// A plugin that hands over pictures of the ship (Protogen Systems Damage Control): (grid, area aspect, cells as Min,Max
    /// pairs) -> null or a picture (see Api/VirtualDisplaysApi.cs SetShipPictures). Null: no ship pictures.
    /// </summary>
    public static Func<IMyCubeGrid, float, List<Vector3I>, Dictionary<string, object>> ShipPictures;
    public static string ShipPicturesName;

    private static Dictionary<string, Delegate> table;
    private static bool loaded;

    public static void Load()
    {
        if (loaded) return;
        try
        {
            MyAPIGateway.Utilities.RegisterMessageHandler(Channel, OnMessage);
            loaded = true;
            Announce();
        }
        catch (Exception e) { Plugin.Log.Write("API failed to start: " + e.Message); }
    }

    public static void Unload()
    {
        if (!loaded) return;
        try { MyAPIGateway.Utilities.UnregisterMessageHandler(Channel, OnMessage); } catch { }
        loaded = false;
        Providers.Clear();
        wheels.Clear();
        clicks.Clear();
        CameraOverlay = null; CameraOverlayName = null;
        TargetOverlay = null; TargetOverlayName = null;
        ShipPictures = null; ShipPicturesName = null;
        VdTheme.Reset();
    }

    /// <summary>Hands the API to everyone listening (again; clients take the latest and add their apps again).</summary>
    public static void Announce()
    {
        if (!loaded) return;
        try { MyAPIGateway.Utilities.SendModMessage(Channel, Table()); } catch (Exception e) { Plugin.Log.Throttled("API announce failed: " + e.Message); }
    }

    private static void OnMessage(object m)
    {
        if (m is string s && s == Request) Announce();
    }

    private static Dictionary<string, Delegate> Table() => table ??= new Dictionary<string, Delegate>
    {
        ["Version"] = new Func<int>(() => Version),
        ["Showing"] = new Func<bool>(() => Desk.Showing),
        ["Open"] = new Func<bool>(() => Desk.Open),
        ["Command"] = new Func<string, string>(ApiCommand),
        ["Describe"] = new Func<string>(Desk.Describe),
        ["AddApps"] = new Action<string, Func<IMyCubeBlock, List<MyTuple<string, string, string>>>, Func<IMyCubeBlock, string, int, Vector4, float, bool>>(AddApps),
        ["RemoveApps"] = new Action<string>(RemoveApps),
        ["SetTheme"] = new Action<Dictionary<string, object>>(SetTheme),
        // added within version 1: clients check the key is there
        ["SetCameraOverlay"] = new Action<string, Func<Sandbox.ModAPI.IMyCameraBlock, string, Vector4, float, bool>>(SetCameraOverlay),
        ["SetShipPictures"] = new Action<string, Func<IMyCubeGrid, float, List<Vector3I>, Dictionary<string, object>>>(SetShipPictures),
        ["SetTargetOverlay"] = new Action<string, Func<Vector4, bool>>(SetTargetOverlay),
        ["CameraView"] = new Func<Sandbox.ModAPI.IMyCameraBlock, MatrixD>(CameraView),
        ["SetAppWheel"] = new Action<string, Func<IMyCubeBlock, string, int, double, bool>>(SetAppWheel),
        ["SetAppClick"] = new Action<string, Func<IMyCubeBlock, string, int, Vector2, int, bool>>(SetAppClick),
    };

    /// <summary>The app providers' wheel handlers, by provider name: (seat, key, slot, notches up +) -> used.</summary>
    private static readonly Dictionary<string, Func<IMyCubeBlock, string, int, double, bool>> wheels = new Dictionary<string, Func<IMyCubeBlock, string, int, double, bool>>();

    public static bool HasWheel => wheels.Count > 0;

    /// <summary>
    /// A /vd command from another plugin or mod. "chat" (showing chat a chat filter hid) is the player's own choice, made in
    /// the settings window or with /vd chat, so it's refused here.
    /// </summary>
    private static string ApiCommand(string args)
    {
        var first = (args ?? "").Trim().Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
        if (first.Length > 0 && first[0].Equals("chat", StringComparison.OrdinalIgnoreCase))
            return "Showing filtered chat is the player's choice: the settings window or /vd chat on|off.";
        return VdSession.Command(args);
    }

    private static void SetAppWheel(string name, Func<IMyCubeBlock, string, int, double, bool> wheel)
    {
        if (string.IsNullOrEmpty(name)) return;
        if (wheel == null) wheels.Remove(name);
        else
        {
            if (!wheels.ContainsKey(name)) Plugin.Log.Write(name + " takes the mouse wheel on its apps");
            wheels[name] = wheel;
        }
    }

    /// <summary>The app providers' click handlers, by provider name: (seat, key, slot, point, button) -> used. The point
    /// is where on the screen, as fractions of its width and height from its top left; button 0 left, 1 right.</summary>
    private static readonly Dictionary<string, Func<IMyCubeBlock, string, int, Vector2, int, bool>> clicks = new Dictionary<string, Func<IMyCubeBlock, string, int, Vector2, int, bool>>();

    public static bool HasClick => clicks.Count > 0;

    private static void SetAppClick(string name, Func<IMyCubeBlock, string, int, Vector2, int, bool> click)
    {
        if (string.IsNullOrEmpty(name)) return;
        if (click == null) clicks.Remove(name);
        else
        {
            if (!clicks.ContainsKey(name)) Plugin.Log.Write(name + " takes clicks on its apps");
            clicks[name] = click;
        }
    }

    /// <summary>A click on a provider's app: true when one of them used it.</summary>
    public static bool Click(IMyCubeBlock seat, string key, int slot, Vector2 point, int button)
    {
        foreach (var kv in clicks)
        {
            try { if (kv.Value(seat, key, slot, point, button)) return true; }
            catch (Exception e) { Plugin.Log.Throttled(kv.Key + " failed on a click: " + e.Message); }
        }
        return false;
    }

    /// <summary>The mouse wheel turned over a provider's app: true when one of them used it.</summary>
    public static bool Wheel(IMyCubeBlock seat, string key, int slot, double notches)
    {
        foreach (var kv in wheels)
        {
            try { if (kv.Value(seat, key, slot, notches)) return true; }
            catch (Exception e) { Plugin.Log.Throttled(kv.Key + " failed on the wheel: " + e.Message); }
        }
        return false;
    }

    private static MatrixD CameraView(Sandbox.ModAPI.IMyCameraBlock camera) =>
        camera is Sandbox.Game.Entities.MyCameraBlock c && !c.Closed ? DeskCamera.View(Desk.Seat(), c) : MatrixD.Identity;

    private static void SetShipPictures(string name, Func<IMyCubeGrid, float, List<Vector3I>, Dictionary<string, object>> pictures)
    {
        if (pictures == null) { if (name == ShipPicturesName) { ShipPictures = null; ShipPicturesName = null; } return; }
        if (ShipPicturesName != name) Plugin.Log.Write(name + " hands over the ship pictures");
        ShipPictures = pictures; ShipPicturesName = name;
    }

    private static void SetCameraOverlay(string name, Func<Sandbox.ModAPI.IMyCameraBlock, string, Vector4, float, bool> draw)
    {
        if (draw == null) { if (name == CameraOverlayName) { CameraOverlay = null; CameraOverlayName = null; } return; }
        if (CameraOverlayName != name) Plugin.Log.Write(name + " draws the camera feeds' overlay");
        CameraOverlay = draw; CameraOverlayName = name;
    }

    private static void SetTargetOverlay(string name, Func<Vector4, bool> draw)
    {
        if (draw == null) { if (name == TargetOverlayName) { TargetOverlay = null; TargetOverlayName = null; } return; }
        if (TargetOverlayName != name) Plugin.Log.Write(name + " draws the target camera's overlay");
        TargetOverlay = draw; TargetOverlayName = name;
    }

    private static void AddApps(string name, Func<IMyCubeBlock, List<MyTuple<string, string, string>>> apps, Func<IMyCubeBlock, string, int, Vector4, float, bool> draw)
    {
        if (string.IsNullOrEmpty(name) || apps == null || draw == null) return;
        int i = Providers.FindIndex(p => p.Name == name);
        var pr = new Provider { Name = name, Apps = apps, Draw = draw };
        if (i >= 0) Providers[i] = pr;
        else
        {
            Providers.Add(pr);
            Plugin.Log.Write(name + " adds its apps to the virtual screens");
        }
    }

    private static void RemoveApps(string name)
    {
        Providers.RemoveAll(p => p.Name == name);
        wheels.Remove(name);
    }

    private static void SetTheme(Dictionary<string, object> theme)
    {
        try { VdTheme.Set(theme); } catch (Exception e) { Plugin.Log.Throttled("theme failed: " + e.Message); }
    }
}
