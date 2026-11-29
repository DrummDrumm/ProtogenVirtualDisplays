using System;
using System.Linq;
using System.Reflection;
using Sandbox.Graphics;
using VRageMath;
using VRageRender;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The Target View plugin (StarCpt, on PluginHub), if it's loaded: whether its picture-in-picture shows, read from its own
/// settings and state (reflection, nothing patched), and moving that picture onto a virtual screen while one shows
/// "CAM - Target camera". Only its live settings change, never its file, and its own spot comes back when the desk is off.
/// Client-side only: it's a camera view of the target you have locked.
/// </summary>
internal static class TargetViewLink
{
    private static bool searched;
    private static int frame;
    private static object settings;
    private static PropertyInfo pPos, pSize, pEnabled;
    private static FieldInfo fTarget, fControlled, fViewport;

    /// <summary>Target View is loaded and turned on.</summary>
    public static bool Present { get; private set; }
    /// <summary>It's drawing its picture now (a target is locked while you're in a cockpit).</summary>
    public static bool Showing { get; private set; }

    /// <summary>Its picture is on a virtual screen now (put back where it was when the screens go).</summary>
    public static bool Held => heldPos != null;

    public static void Update()
    {
        frame++;
        if (!searched && frame % 300 == 1) Find();
        if (settings == null) { Present = Showing = false; return; }
        try
        {
            Present = pEnabled == null || (bool)pEnabled.GetValue(settings);
            Showing = Present && fTarget?.GetValue(null) != null && fControlled?.GetValue(null) != null;
            if (Showing && fViewport != null)
            {
                object vp = fViewport.GetValue(null);
                float F(string n) => Convert.ToSingle(vp.GetType().GetField(n)?.GetValue(vp) ?? 0f);
                if (F("Width") < 20 || F("Height") < 20) Showing = false;
            }
        }
        catch (Exception e)
        {
            Plugin.Log.Write("Target View link stopped: " + e.Message);
            settings = null; Present = Showing = false;
        }
    }

    private static void Find()
    {
        try
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetType("TargetView.Plugin", false) != null);
            if (asm == null) return;
            searched = true;
            var plugin = asm.GetType("TargetView.Plugin");
            settings = plugin.GetProperty("Settings", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            if (settings == null) { searched = false; return; }
            var st = settings.GetType();
            pPos = st.GetProperty("Position"); pSize = st.GetProperty("Size"); pEnabled = st.GetProperty("Enabled");
            var mgr = asm.GetType("TargetView.TargetViewManager");
            const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
            fTarget = mgr?.GetField("_target", any); fControlled = mgr?.GetField("_controlled", any); fViewport = mgr?.GetField("_lastViewport", any);
            if (pPos == null || pSize == null) { settings = null; return; }
            Plugin.Log.Write("Target View found: CAM - Target camera can show its picture on a virtual screen.");
        }
        catch (Exception e) { Plugin.Log.Write("Target View lookup failed: " + e.Message); settings = null; }
    }

    private static Vector2I? heldPos, heldSize;

    /// <summary>How far inside the display's edges the picture is kept: more than a screen moves in one frame.</summary>
    private const int Edge = 32;

    /// <summary>
    /// The part of <paramref name="r"/> Target View may be given. It copies its picture to the display without checking it
    /// fits, and a copy reaching past an edge takes the graphics device down (the game crashes), so only the part well
    /// inside the display; with next to none of it there, a spot right off the display, which Target View skips.
    /// </summary>
    private static (Vector2I Pos, Vector2I Size) Inside(RectangleF r, Vector2I display)
    {
        int x0 = (int)Math.Ceiling(Math.Max(r.X, Edge)), y0 = (int)Math.Ceiling(Math.Max(r.Y, Edge));
        int x1 = (int)Math.Floor(Math.Min(r.X + r.Width, display.X - Edge)), y1 = (int)Math.Floor(Math.Min(r.Y + r.Height, display.Y - Edge));
        if (x1 - x0 < 40 || y1 - y0 < 40) return (new Vector2I(100000, 100000), new Vector2I(64, 48));
        return (new Vector2I(x0, y0), new Vector2I(x1 - x0, y1 - y0));
    }

    /// <summary>
    /// The display's size as the main thread can trust it. Not the renderer's back buffer resolution: that's whatever is
    /// being rendered right now (a camera feed's or Target View's own size), which moved the picture off for a frame.
    /// The smaller of the window and the main scene's picture, so the copy always fits.
    /// </summary>
    private static Vector2I DisplaySize()
    {
        var full = MyGuiManager.GetFullscreenRectangle();
        var size = new Vector2I(full.Width, full.Height);
        var main = DeskCamera.MainSize;
        return main.X > 0 && main.Y > 0 ? new Vector2I(Math.Min(size.X, main.X), Math.Min(size.Y, main.Y)) : size;
    }

    /// <summary>
    /// The renderer reads these as they change: the size is first cut to what fits at both spots, then the spot moves, then
    /// the size is set.
    /// </summary>
    private static void Move(Vector2I pos, Vector2I size)
    {
        var was = (Vector2I)pSize.GetValue(settings);
        if ((Vector2I)pPos.GetValue(settings) == pos && was == size) return;
        pSize.SetValue(settings, new Vector2I(Math.Min(was.X, size.X), Math.Min(was.Y, size.Y)));
        pPos.SetValue(settings, pos);
        pSize.SetValue(settings, size);
    }

    /// <summary>
    /// The target camera screen: Target View's picture goes to this rect (screen pixels), as far as it's on the display,
    /// while it's given, and back to its own spot when it's null.
    /// </summary>
    public static void Place(RectangleF? at)
    {
        if (settings == null || pPos == null || pSize == null) return;
        try
        {
            if (at is RectangleF r)
            {
                if (heldPos == null) { heldPos = (Vector2I)pPos.GetValue(settings); heldSize = (Vector2I)pSize.GetValue(settings); }
                var (pos, size) = Inside(r, DisplaySize());
                Move(pos, size);
            }
            else if (heldPos != null)
            {
                Move(heldPos.Value, heldSize.Value);
                heldPos = heldSize = null;
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("Target View placing failed: " + e.Message); }
    }
}
