using System;
using HarmonyLib;
using Sandbox.Game.Gui;
using Sandbox.Game.World;
using VRage.Plugins;
using VRage.Utils;

namespace ProtogenVirtualDisplays;

// ReSharper disable once UnusedType.Global
public class Plugin : IPlugin
{
    public const string Name = "Protogen Systems - Virtual Displays";
    private Harmony harmony;

    [System.Runtime.CompilerServices.MethodImplAttribute(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public void Init(object gameInstance)
    {
        try
        {
            harmony = new Harmony("ProtogenVirtualDisplays");
            harmony.PatchAll(typeof(Plugin).Assembly);
            SpriteRedirect.Patch(harmony);
        }
        catch (Exception e) { Log.Write("patching failed, the virtual screens won't draw: " + e); }
        DeskCamera.Init();
        TargetViewLink.Init();
        VdCursor.Init();
        Desk.MakeMaterials();
        Hud.LoadAreas();
        Api.HudAreasVanilla.Load();
    }

    public void Update()
    {
        try
        {
            VdSettingsScreen.CheckHotkey();
            if (MySession.Static == null) return;
            ChatLog.Enabled = VdConfig.Current.ShowFilteredChat;
            ReactorLcd.Update();
            Desk.Update();
            VdCursor.Update();
            DeskCamera.Tick();
            TargetViewLink.Update();
        }
        catch (Exception e) { Log.Throttled("update failed: " + e.Message); }
    }

    /// <summary>Pulsar's Config button.</summary>
    public void OpenConfigDialog() => VdSettingsScreen.Open();

    public void Dispose()
    {
        try { harmony?.UnpatchAll("ProtogenVirtualDisplays"); } catch { }
        DeskCamera.Dispose();
        TargetViewLink.Dispose();
        VdCursor.Dispose();
        Hud.UnloadAreas();
    }

    internal static class Log
    {
        private static DateTime next;
        public static void Write(string msg)
        {
            try { MyLog.Default?.WriteLineAndConsole("Virtual Displays: " + msg); } catch { }
        }
        public static void Throttled(string msg)
        {
            if (DateTime.UtcNow < next) return;
            next = DateTime.UtcNow.AddSeconds(10);
            Write(msg);
        }
    }
}

/// <summary>The virtual screens are drawn with the HUD, after the game's own scene (and its HUD).</summary>
[HarmonyPatch(typeof(MyGuiScreenGamePlay), nameof(MyGuiScreenGamePlay.Draw))]
internal static class GamePlayDrawPatch
{
    private static void Postfix(bool __result)
    {
        if (!__result) return;
        try
        {
            if (MySession.Static == null || MyHud.CutsceneHud) { DeskCamera.Clear(); return; }
            if (VdConfig.Current.HideWithGameHud && (!MyHud.IsVisible || MyHud.MinimalHud || MyHud.IsHudMinimal)) { DeskCamera.Clear(); return; }
            // the full-screen dock camera (Docking Solutions plugin) owns the screen: no virtual screens, no feeds
            if (DockingLink.Showing) { Desk.Hide(); DeskCamera.Clear(); return; }
            // The screens' billboards go under every other one of this frame. They are drawn after post-processing, a
            // pass the game doesn't sort: later in the list is on top. Other HUDs made of the same billboards (Rich HUD
            // menus such as Flip and Burn's N list, Text HUD) were added during the game's Draw, before this, so the
            // screens covered them.
            var list = VRageRender.MyRenderProxy.BillboardsWrite;
            int before;
            lock (list) before = list.Count;
            Desk.Draw();
            lock (list)
            {
                int added = list.Count - before;
                if (added > 0 && before > 0)
                {
                    // move them to the front in place (a rotation by three reversals): no list is made each frame
                    int count = list.Count;
                    list.Reverse(0, count);
                    list.Reverse(0, added);
                    list.Reverse(added, count - added);
                }
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("draw failed: " + e); }
    }
}
