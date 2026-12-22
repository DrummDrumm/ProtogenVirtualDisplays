using System;

using VRage.Input;
using VRageMath;

namespace ProtogenVirtualDisplays;

/// <summary>
/// Clicking the virtual screens with the mouse cursor the Protogen plugins share (<see cref="SharedCursor"/>): hold its key
/// (Ctrl+Alt unless changed), click, and let go to return to the game.
/// </summary>
internal static class VdCursor
{
    private const string Owner = "ProtogenVirtualDisplays";

    /// <summary>The hotbar item under the cursor (drawn lit): screen -1 = none.</summary>
    public static (int Slot, CamHotbar.Kind Kind, int Index) Hover = (-1, CamHotbar.Kind.None, 0);


    /// <summary>What's under the cursor on a ship app (drawn outlined): screen -1 = nothing.</summary>
    public static (int Slot, RectangleF Rect, string Name) Key = (-1, default, null);

    /// <summary>The ship app screen the cursor is over (it shows its DETAILS button), -1 = none.</summary>
    public static int Screen = -1;

    private static bool Enabled => !string.IsNullOrEmpty(VdConfig.Current.CursorKeys) && Desk.Showing;

    public static void Init() => SharedCursor.Listen(Owner, () =>
    {
        try { Point(); } catch (Exception e) { Plugin.Log.Throttled("cursor: " + e.Message); }
    });

    public static void Dispose() => SharedCursor.Unlisten(Owner);

    /// <summary>Every update.</summary>
    public static void Update()
    {
        if (!SharedCursor.Offer(Enabled && Desk.Clickable)) Away();
    }

    /// <summary>Once per input frame while the cursor is up: what it's over, and a click on it.</summary>
    private static void Point()
    {
        var input = MyInput.Static;
        if (input == null || !Enabled) { Away(); return; }
        var mouse = SharedCursor.Mouse;
        var seat = Desk.Seat();
        if (seat == null || !Desk.ScreenAt(mouse, out int slot, out string app, out float x, out float y, out float w, out float h))
        {
            Away();
            return;
        }
        if (!DeskCamera.IsCamera(app))
        {
            // a ship app: its sections, buttons and keys; right click steps back out
            SetHover((-1, CamHotbar.Kind.None, 0));
            // the wheel: to an app from another plugin that takes it (the system map zooms)
            int turn = input.DeltaMouseScrollWheelValue();
            if (turn != 0 && VdApi.HasWheel && SharedCursor.Claim(Owner) && VdApi.Wheel(seat, app, slot, Math.Max(-4, Math.Min(4, turn / 120.0))))
            {
                Desk.Redraw(slot);
                return;
            }
            // another plugin's app takes the wheel and clicks only: no keys or DETAILS button of the ship apps on it
            if (!ShipApps.Is(app))
            {
                SetScreen(-1); SetKey((-1, default, null));
                bool lc = input.IsNewLeftMousePressed(), rc = input.IsNewRightMousePressed();
                if ((lc || rc) && VdApi.HasClick && w > 0 && h > 0 && SharedCursor.Claim(Owner)
                    && VdApi.Click(seat, app, slot, new Vector2(x / w, y / h), lc ? 0 : 1)) Desk.Redraw(slot);
                return;
            }
            SetScreen(slot);
            // the wheel scrolls the list under the mouse
            if (turn != 0 && Desk.WheelAt(slot, x, y) is Action<int> scroll && SharedCursor.Claim(Owner))
            {
                scroll(Math.Sign(turn));
                Desk.Redraw(slot);
                return;
            }
            if (input.IsNewRightMousePressed())
            {
                if (SharedCursor.Claim(Owner) && ShipNav.Back(seat, slot, app)) { SetKey((-1, default, null)); Desk.Redraw(slot); }
                return;
            }
            if (!Desk.ZoneAt(slot, x, y, out var zone)) { SetKey((-1, default, null)); return; }
            SetKey((slot, zone.Rect, zone.Name));
            if (!input.IsNewLeftMousePressed() || !SharedCursor.Claim(Owner)) return;
            zone.Press(seat);
            SetKey((-1, default, null)); // what was there may be gone
            Desk.Redraw(slot);
            return;
        }
        SetScreen(-1);
        SetKey((-1, default, null));
        var kind = CamHotbar.Kind.None;
        int index = 0;
        if (DeskCamera.IsHub(app))
        {
            var names = DeskCamera.GroupNames(seat.CubeGrid);
            string group = DeskCamera.GroupOf(seat, slot, app);
            var (_, _, cameras) = DeskCamera.Current(seat, slot, app);
            (kind, index) = CamHotbar.HitTest(w, h, names.Count, names.FindIndex(n => n.Equals(group, StringComparison.OrdinalIgnoreCase)), cameras, x, y);
        }
        SetHover(kind == CamHotbar.Kind.None ? (-1, kind, 0) : (slot, kind, index));

        bool left = input.IsNewLeftMousePressed(), right = input.IsNewRightMousePressed();
        int wheel = input.DeltaMouseScrollWheelValue();
        // a single camera's screen has nothing to step through: it only zooms
        if (!DeskCamera.IsGroup(app)) left = right = false;
        if ((!left && !right && wheel == 0) || !SharedCursor.Claim(Owner)) return;
        // up zooms in, down out
        if (wheel != 0) DeskCamera.Zoom(seat, slot, app, Math.Sign(wheel));
        else switch (kind)
        {
            case CamHotbar.Kind.Group: DeskCamera.PickGroup(seat, slot, index); break;
            case CamHotbar.Kind.Previous: DeskCamera.StepGroup(seat, slot, -1); break;
            case CamHotbar.Kind.Next: DeskCamera.StepGroup(seat, slot, 1); break;
            case CamHotbar.Kind.Camera: DeskCamera.PickCamera(seat, slot, app, index); break;
            // the picture itself: left the next camera, right the one before
            default: DeskCamera.StepCamera(seat, slot, app, left ? 1 : -1); break;
        }
        Desk.Redraw(slot);
    }

    private static void Away()
    {
        SetHover((-1, CamHotbar.Kind.None, 0));
        SetKey((-1, default, null));
        SetScreen(-1);
    }

    private static void SetScreen(int now)
    {
        if (now == Screen) return;
        if (Screen >= 0) Desk.Redraw(Screen);
        Screen = now;
        if (Screen >= 0) Desk.Redraw(Screen);
    }

    private static void SetKey((int Slot, RectangleF Rect, string Name) now)
    {
        if (now.Slot == Key.Slot && now.Rect.Equals(Key.Rect)) return;
        if (Key.Slot >= 0) Desk.Redraw(Key.Slot);
        Key = now;
        if (Key.Slot >= 0) Desk.Redraw(Key.Slot);
    }

    private static void SetHover((int Slot, CamHotbar.Kind Kind, int Index) now)
    {
        if (now == Hover) return;
        if (Hover.Slot >= 0) Desk.Redraw(Hover.Slot);
        Hover = now;
        if (Hover.Slot >= 0) Desk.Redraw(Hover.Slot);
    }
}
