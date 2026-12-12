using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Whether the Protogen Star Map mod has its full-screen map open. The mod says so with a mod message (true on
/// opening and twice a second while open, false on closing); two seconds without one counts as closed, so a world
/// that unloads with the map open does not leave this plugin's panels hidden. Without the mod nothing is ever heard
/// and this is always false.
/// </summary>
internal static class StarMapSignal
{
    private const long Channel = 40718001;
    /// <summary>The mod's full API: register here, send "ApiRequest", and it answers with a Dictionary&lt;string, Delegate&gt;.</summary>
    private const long ApiChannel = 40718002;
    private static VRage.Game.ModAPI.IMyUtilities apiUtilities;
    private static bool apiAsked;
    private static Func<bool> isSideMapOpen;
    private static Func<Vector4> mapArea;
    private static DateTime nextAsk;
    private static bool listening;
    private static VRage.Game.ModAPI.IMyUtilities utilities;
    private static long openAt;

    public static bool MapOpen
    {
        get
        {
            try
            {
                if (!listening)
                {
                    var u = MyAPIUtilities.Static;
                    if (u == null) return false;
                    // the game's one utilities object, which outlives the worlds: registered once, let go when the plugin is
                    u.RegisterMessageHandler(Channel, Heard);
                    utilities = u;
                    listening = true;
                }
                return openAt != 0 && DateTime.UtcNow.Ticks - openAt < 2 * TimeSpan.TicksPerSecond;
            }
            catch { return false; }
        }
    }

    /// <summary>The 3D Star Map plugin's full-screen map is the screen with the focus (its friendly name is "SDX2SystemMap").</summary>
    public static bool PluginMapOpen
    {
        get
        {
            try { return Sandbox.Graphics.GUI.MyScreenManager.GetScreenWithFocus()?.GetFriendlyName() == "SDX2SystemMap"; }
            catch { return false; }
        }
    }

    /// <summary>
    /// The small map beside Flip and Burn's list covers this part of the screen (pixels): a screen or HUD panel there isn't
    /// drawn while it's up, so it doesn't cover the map. Asks the mod for its API on the first call of each world (again
    /// every 10 s until it answers); false without the mod.
    /// </summary>
    public static bool SideMapCovers(float x, float y, float w, float h)
    {
        try
        {
            Ask();
            if (isSideMapOpen == null || mapArea == null || !isSideMapOpen()) return false;
            var a = mapArea();
            if (a.Z <= 0 || a.W <= 0) return false;
            return x < a.X + a.Z && a.X < x + w && y < a.Y + a.W && a.Y < y + h;
        }
        catch { return false; }
    }

    private static void Ask()
    {
        if (isSideMapOpen != null || DateTime.UtcNow < nextAsk) return;
        nextAsk = DateTime.UtcNow.AddSeconds(10);
        var u = MyAPIGateway.Utilities;
        if (u == null || Sandbox.Game.World.MySession.Static == null) return;
        if (!apiAsked) { u.RegisterMessageHandler(ApiChannel, Answer); apiUtilities = u; apiAsked = true; }
        u.SendModMessage(ApiChannel, "ApiRequest");
    }

    private static void Answer(object message)
    {
        // our own request comes back too (a string): only the mod's table counts
        if (!(message is IReadOnlyDictionary<string, Delegate> api)) return;
        isSideMapOpen = api.TryGetValue("IsSideMapOpen", out var d) ? d as Func<bool> : null;
        mapArea = api.TryGetValue("MapArea", out d) ? d as Func<Vector4> : null;
    }

    /// <summary>A world closing: whatever the map was doing there is over, and its API with it (asked again in the next).</summary>
    public static void Reset()
    {
        openAt = 0;
        try { if (apiAsked && apiUtilities != null) apiUtilities.UnregisterMessageHandler(ApiChannel, Answer); } catch { }
        apiUtilities = null; apiAsked = false; isSideMapOpen = null; mapArea = null; nextAsk = DateTime.MinValue;
    }

    /// <summary>The plugin unloading: stops listening.</summary>
    public static void Unload()
    {
        Reset();
        try { if (listening && utilities != null) utilities.UnregisterMessageHandler(Channel, Heard); } catch { }
        utilities = null;
        listening = false;
        openAt = 0;
    }

    private static void Heard(object message)
    {
        openAt = message is bool open && open ? DateTime.UtcNow.Ticks : 0;
    }
}
