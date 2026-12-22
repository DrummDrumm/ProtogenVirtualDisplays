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
        SecondScreen.Load();
    }

    private bool drawPatched;

    /// <summary>
    /// The game screen's Draw is patched on the first Update, not in Init. Patching it compiles it at once, and on .NET 10
    /// the small game methods it calls are then inlined into it: a plugin whose Init runs later and patches one of those
    /// (Drydock's backdrop, skybox changers) never sees its patch run. By the first Update every plugin's Init is done.
    /// The renderer's patches stay in Init, so none lands while the render thread is drawing.
    /// </summary>
    private void PatchDraw()
    {
        drawPatched = true;
        try
        {
            harmony?.Patch(AccessTools.Method(typeof(MyGuiScreenGamePlay), nameof(MyGuiScreenGamePlay.Draw)),
                postfix: new HarmonyMethod(typeof(GamePlayDrawPatch), nameof(GamePlayDrawPatch.Postfix)));
        }
        catch (Exception e) { Log.Write("patching the game screen failed, the virtual screens won't draw: " + e); }
    }

    public void Update()
    {
        if (!drawPatched) PatchDraw();
        try
        {
            VdSettingsScreen.CheckHotkey();
            SecondScreen.Update();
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
        StarMapSignal.Unload();
        SecondScreen.Unload();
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

/// <summary>The virtual screens are drawn with the HUD, after the game's own scene (and its HUD). Applied by Plugin.PatchDraw.</summary>
internal static class GamePlayDrawPatch
{
    /// <summary>
    /// A game window has the focus over the game: the pause menu, a settings window, the terminal, the 3D Star Map
    /// plugin's full map ("SDX2SystemMap"). Not chat (by its name, so a plugin's own chat window counts too), the shared
    /// Protogen cursor screen, or this plugin's own settings, where the panels stay up so changes show as they're made.
    /// </summary>
    private static bool UnderMenu
    {
        get
        {
            var focus = Sandbox.Graphics.GUI.MyScreenManager.GetScreenWithFocus();
            if (focus == null || focus is MyGuiScreenGamePlay || focus is VdSettingsScreen) return false;
            string name = focus.GetFriendlyName() ?? "";
            return name != SharedCursor.Name && name.IndexOf("chat", StringComparison.OrdinalIgnoreCase) < 0;
        }
    }

    internal static void Postfix(bool __result)
    {
        if (!__result) return;
        try
        {
            if (MySession.Static == null) { DeskCamera.Clear(); return; }
            // the second screen's window is on another monitor: kept up to date whatever covers the game's own screen
            SecondScreen.Draw();
            if (MyHud.CutsceneHud) { DeskCamera.Clear(); return; }
            // the Star Map mod's full-screen map, or a game window over the game (the pause menu, the 3D Star Map plugin's full
            // map, the terminal): hidden as for the dock camera, so they don't cover it and no clicks land on them
            if (StarMapSignal.MapOpen || UnderMenu) { Desk.Hide(); DeskCamera.Clear(); return; }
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
