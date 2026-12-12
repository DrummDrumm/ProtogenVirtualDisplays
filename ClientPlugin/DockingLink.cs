using System;
using System.Collections.Generic;
using ProtogenDocking.Api;
using Sandbox.Game.Entities;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The bridge to the Protogen Systems Docking Solutions plugin (DockingSolutionsApi.cs is a copy of its Api/ file): the
/// virtual screens show its Docking Assist and the live dock camera feed, and step aside while its full-screen dock camera
/// is up. Without that plugin, the dock apps aren't offered and a screen already set to one says so.
/// </summary>
internal static class DockingLink
{
    public const string NotLoaded = "Docking Solutions plugin not loaded";
    public static readonly DockingSolutionsApi Api = new DockingSolutionsApi();
    private static readonly List<MySprite> sprites = new List<MySprite>();

    public static bool Ready => Api.IsReady;

    public static void Load()
    {
        try { Api.Load(() => Plugin.Log.Write("Docking Solutions found: the dock apps show on the virtual screens")); }
        catch (Exception e) { Plugin.Log.Write("Docking Solutions link failed: " + e.Message); }
    }

    public static void Unload()
    {
        Calls.Clear(); lastCall = 0; callsAt = -100;
        try { Api.Unload(); } catch { }
    }

    /// <summary>The full-screen dock camera fills the screen now: the virtual screens step aside.</summary>
    public static bool Showing => Ready && Api.Showing();

    public static float LensFovY(float w, float h) => Ready ? Api.LensFovY(w, h) : 0;

    /// <summary>A Docking Control radio call (flavour: made on this PC about your own docking, nothing is sent).</summary>
    public sealed class Call
    {
        public string From = "", Text = "";
        /// <summary>0 normal, 1 good (cleared, docked), 2 warning (slow down, go around).</summary>
        public int Level;
        /// <summary>Said by you, not Control.</summary>
        public bool Pilot;
        public DateTime At;
    }

    /// <summary>Docking Control's recent calls, oldest first (the last 40), for apps that show messages (Comms).</summary>
    public static readonly List<Call> Calls = new List<Call>();
    private static int lastCall;
    private static double callsAt = -100;

    /// <summary>Picks up new calls, at most twice a second; empty without Docking Solutions or with Control off.</summary>
    public static List<Call> ControlCalls()
    {
        double now = ReactorApp.Now;
        if (now - callsAt < 0.5) return Calls;
        callsAt = now;
        try
        {
            if (!Ready) { Calls.Clear(); lastCall = 0; return Calls; }
            var list = Api.ControlCalls(lastCall);
            // a new world (or a reload) numbers from 1 again
            if (list.Count > 0 && list[0].Item1 <= lastCall) { Calls.Clear(); lastCall = 0; list = Api.ControlCalls(0); }
            foreach (var c in list)
            {
                Calls.Add(new Call { From = c.Item2 ?? "", Text = c.Item3 ?? "", Level = c.Item4, Pilot = c.Item5, At = c.Item6 });
                lastCall = Math.Max(lastCall, c.Item1);
            }
            if (Calls.Count > 40) Calls.RemoveRange(0, Calls.Count - 40);
        }
        catch (Exception e) { Plugin.Log.Throttled("Docking Control calls failed: " + e.Message); }
        return Calls;
    }

    /// <summary>The Docking Assist into a virtual screen's canvas (W x H, from its top-left).</summary>
    /// <returns>True if Docking Solutions faded it to the opacity itself (so it mustn't be faded again).</returns>
    public static bool DrawAssist(VdCanvas c, MyCubeBlock seat, float w, float h, ref object state, bool live, float opacity = 1)
    {
        if (state == null) state = Api.NewScreen();
        bool faded = Api.SetOpacity(state, opacity);
        sprites.Clear();
        Api.DrawAssist(seat, new Vector4(0, 0, w, h), live, state, sprites);
        c.AddSprites(sprites, 0, 0);
        return faded;
    }

    /// <summary>The dock camera's guidance over the live dock feed, at x, y (w x h).</summary>
    /// <returns>True if Docking Solutions faded it to the opacity itself.</returns>
    public static bool DrawOverlay(VdCanvas c, MyCubeBlock seat, float x, float y, float w, float h, ref object state, float opacity = 1)
    {
        if (state == null) state = Api.NewScreen();
        bool faded = Api.SetOpacity(state, opacity);
        sprites.Clear();
        Api.DrawOverlay(seat, new Vector4(0, 0, w, h), state, sprites);
        c.AddSprites(sprites, x, y);
        return faded;
    }
}
