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
        try { Api.Unload(); } catch { }
    }

    /// <summary>The full-screen dock camera fills the screen now: the virtual screens step aside.</summary>
    public static bool Showing => Ready && Api.Showing();

    public static float LensFovY(float w, float h) => Ready ? Api.LensFovY(w, h) : 0;

    /// <summary>The Docking Assist into a virtual screen's canvas (W x H, from its top-left).</summary>
    public static void DrawAssist(VdCanvas c, MyCubeBlock seat, float w, float h, ref object state, bool live)
    {
        if (state == null) state = Api.NewScreen();
        sprites.Clear();
        Api.DrawAssist(seat, new Vector4(0, 0, w, h), live, state, sprites);
        c.AddSprites(sprites, 0, 0);
    }

    /// <summary>The dock camera's guidance over the live dock feed, at x, y (w x h).</summary>
    public static void DrawOverlay(VdCanvas c, MyCubeBlock seat, float x, float y, float w, float h, ref object state)
    {
        if (state == null) state = Api.NewScreen();
        sprites.Clear();
        Api.DrawOverlay(seat, new Vector4(0, 0, w, h), state, sprites);
        c.AddSprites(sprites, x, y);
    }
}
