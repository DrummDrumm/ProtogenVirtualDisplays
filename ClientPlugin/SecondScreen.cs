using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Sandbox.Game.World;
#if !LINUX
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

#if LINUX
#pragma warning disable CS0169, CS0414, CS0649 // the window's fields and the preview's are unused without WinForms
#endif

namespace ProtogenVirtualDisplays;

/// <summary>
/// The second screen: a window of its own on another monitor with screens on it, each running an app as the HUD panels do
/// (settings, 2nd Screen tab). It joins the Protogen second screen (<see cref="SecondScreenHub"/>) shared with the System
/// Map, Damage Control and Docking Solutions: the map leads it and gives this window a column beside the map; with no map,
/// the first plugin there leads. The tab's preview shows the whole monitor as laid out, and can show, hide and set up the
/// other plugins' windows through the hub.
///
/// The screens are recorded on the game thread a few times a second, as plain shapes and text measured with the game's own
/// fonts, and the window paints them with GDI+ on its own thread. Clicks and the wheel on a screen work as on the HUD.
/// Camera and Target View pictures stay in the game (their frame and a note show). Windows only: on Linux (Pulsar defines
/// LINUX) there is no WinForms, so the window is left out.
/// </summary>
internal static class SecondScreen
{
    public const string HubName = "Virtual Displays";
    public static int Slots => Desk.SecondSlots;
    public const int DefaultShare = 40;

    private static SecondScreenHub hub;
    private static bool hidden;
    private static int cachedVersion = -1;
    private static List<HudPanel> cached = new List<HudPanel>();

    /// <summary>The screens now (don't change them: use Change).</summary>
    public static List<HudPanel> Panels
    {
        get
        {
            if (cachedVersion != VdConfig.Version) { cached = Hud.Parse(VdConfig.Current.Second); cachedVersion = VdConfig.Version; }
            return cached;
        }
    }

    public static void Change(Action<List<HudPanel>> change)
    {
        var list = Panels.Select(p => p.Copy()).ToList();
        change(list);
        string text = Hud.Format(list.Take(Slots));
        VdConfig.Change(x => x.Second = text);
    }

    public static bool Wanted => VdConfig.Current.SecondOn;
    /// <summary>What the tab says while a second screen is on but the game has the only monitor.</summary>
    public const string NeedsMonitor = "Needs a second monitor";

    /// <summary>The hub (null before Load): the settings tab reads the other plugins' windows from it.</summary>
    public static SecondScreenHub Hub => hub;

    public static void Load()
    {
        try
        {
            hub = new SecondScreenHub(HubName, SecondScreenHub.VirtualDisplaysOrder, () => Wanted && HasMonitor && MySession.Static != null, () => IsOpen, SetShown,
                () => VdConfig.Current.SecondShare, PlaceFromHub, () => Full, Get, SetKey);
            hub.Load();
        }
        catch (Exception e) { Plugin.Log.Write("second screen hub failed: " + e.Message); hub = null; }
    }

    public static void Unload()
    {
        try { hub?.Unload(); } catch { }
        hub = null;
        Close();
    }

    /// <summary>The setting: on or off (saved).</summary>
    public static void SetOn(bool on)
    {
        hidden = false;
        VdConfig.Change(x => x.SecondOn = on);
        if (!on) Close();
    }

    /// <summary>The hub's button: show or hide the window (not saved).</summary>
    private static void SetShown(bool on)
    {
        hidden = !on;
        if (!on) Close();
    }

    /// <summary>Hidden with the hub's button or its close button: the setting is still on.</summary>
    public static bool Hidden => hidden;

    /// <summary>Shows the window again after it was hidden (the settings tab).</summary>
    public static void Show() { hidden = false; closedHere = false; }

    private static object Get(string key)
    {
        var s = VdConfig.Current;
        switch (key)
        {
            case "On": return s.SecondOn;
            case "Share": return s.SecondShare;
            case "Fill": return s.SecondFill;
            case "Monitor": return s.SecondMonitor ?? "";
            case "Device": return DeviceNow();
            default: return null;
        }
    }

    private static void SetKey(string key, object value)
    {
        switch (key)
        {
            case "On": if (value is bool on) SetOn(on); break;
            case "Share": if (value is int pct) { VdConfig.Change(x => x.SecondShare = Math.Max(10, Math.Min(70, pct))); hub?.Replaced(); } break;
            case "Fill": if (value is bool fill) SetFill(fill); break;
            case "Monitor": if (value is string m) SetMonitor(m); break;
        }
    }

    /// <summary>The monitor it stands on: a DeviceName, or "" for Auto, with the others (saved, and moved there at once).</summary>
    public static void SetMonitor(string device)
    {
        VdConfig.Change(x => x.SecondMonitor = device ?? "");
#if !LINUX
        if (IsOpen && !win.Full && Monitor() is SecondScreenHub.Mon m && m.Device != DeviceNow()) win.MoveTo(Rect(m));
#endif
        Relayout();
    }

    /// <summary>Fill its place without a border, or a normal window you move (saved).</summary>
    public static void SetFill(bool fill)
    {
        VdConfig.Change(x => x.SecondFill = fill);
#if !LINUX
        if (IsOpen && !(hub?.Shared ?? false)) win.SetFill(fill);
#endif
        hub?.Replaced();
        nextPlace = 0;
    }

    public static string State => !Available ? Unavailable
        : !Wanted ? "Off"
        : !HasMonitor ? NeedsMonitor
        : hidden ? "On, hidden (its button at the top of the second screen, or Show below, brings it back)"
        : IsOpen ? "On" + (Full ? "" : " (a normal window)")
        : MySession.Static == null ? "On (opens in a world)" : "On";

    private static bool closedHere;
    private static double nextPlace, nextLead, lastFrame;

    /// <summary>The window's screens as last laid out (window pixels), for its clicks: index into Panels, and the box.</summary>
    private static readonly List<(int K, float X, float Y, float W, float H)> placed = new List<(int, float, float, float, float)>();

#if LINUX
    public static readonly bool Available = false;
    public const string Unavailable = "Not available on Linux (the window needs Windows)";
    public static bool IsOpen => false;
    private static bool Full => false;
    public static bool HasMonitor => false;
    private static string DeviceNow() => "";
    private static void PlaceFromHub(string d, int x, int y, int w, int h) { }
    private static void Close() { }
    public static void Update() { }
    public static void Draw() { }
#else
    public static readonly bool Available = true;
    public const string Unavailable = "";
    private static SecondWindow win;

    public static bool IsOpen => win != null && !win.Gone;
    private static bool Full => IsOpen && win.Full;

    /// <summary>The monitor it was given last: with the setting on Auto it stays there while that one may be used.</summary>
    private static string lastMonitor;

    /// <summary>The monitor it goes on: the setting's, else the last one, else the first that may be used (never the game's);
    /// null when there is none.</summary>
    private static SecondScreenHub.Mon Monitor()
    {
        var m = SecondScreenHub.Pick(VdConfig.Current.SecondMonitor, lastMonitor);
        if (m != null) lastMonitor = m.Device;
        return m;
    }

    private static Rectangle Rect(SecondScreenHub.Mon m) => new Rectangle(m.Bounds.X, m.Bounds.Y, m.Bounds.W, m.Bounds.H);

    private static string DeviceNow()
    {
        try { return IsOpen ? Screen.FromRectangle(win.Where).DeviceName : Monitor()?.Device ?? ""; } catch { return ""; }
    }

    private static void Open()
    {
        try
        {
            var scr = Monitor();
            if (scr == null) return;
            var bounds = Rect(scr);
            bool fill = VdConfig.Current.SecondFill;
            var ready = new ManualResetEventSlim();
            SecondWindow made = null;
            var t = new Thread(() =>
            {
                try { made = new SecondWindow(fill, bounds); ready.Set(); Application.Run(made); }
                catch (Exception e) { Plugin.Log.Throttled("second screen window failed: " + e.Message); ready.Set(); }
            }) { IsBackground = true, Name = "Virtual Displays second screen" };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            ready.Wait(3000);
            win = made;
            hubPlace = null;
            hub?.Replaced();
            nextPlace = 0;
            lastFrame = 0;
        }
        catch (Exception e) { Plugin.Log.Throttled("second screen opening failed: " + e.Message); }
    }

    private static void Close()
    {
        var w = win;
        win = null;
        try { w?.Shut(); } catch { }
    }

    /// <summary>The place the leader gave last. It sends one only when it changes, so it's kept and set again in Update.</summary>
    private static Rectangle? hubPlace;

    /// <summary>The leader says where to stand (game thread).</summary>
    private static void PlaceFromHub(string device, int x, int y, int w, int h)
    {
        hubPlace = new Rectangle(x, y, w, h);
        if (IsOpen && win.Full) win.Place(hubPlace.Value);
    }

    /// <summary>
    /// There is a monitor besides the game's, looked at twice a second. Without one the second screen stays off, whatever the
    /// setting says: it would cover the game. The setting is kept, so the window opens by itself once there is one.
    /// </summary>
    public static bool HasMonitor
    {
        get
        {
            double now = Now;
            if (now < nextCount) return hasMonitor;
            nextCount = now + 0.5;
            try { hasMonitor = SecondScreenHub.Available; } catch { hasMonitor = false; }
            return hasMonitor;
        }
    }
    private static bool hasMonitor;
    private static double nextCount;

    /// <summary>Every frame, from Plugin.Update: opens and closes the window, leads the shared screen when first, and its clicks.</summary>
    public static void Update()
    {
        if (hub == null) return;
        try
        {
            hub.Tick();
            bool inWorld = MySession.Static != null;
            if (!Wanted || !inWorld || !HasMonitor) { closedHere = false; hidden = hidden && Wanted && inWorld; if (win != null) Close(); Lead(); return; }
            if (win == null)
            {
                if (!hidden && !closedHere && Monitor() != null) { Open(); if (win == null) closedHere = true; }
                Lead();
                return;
            }
            if (win.Gone)
            {
                // its close button: hidden, and its button in the row or the tab brings it back
                win = null;
                hidden = true;
                Lead();
                return;
            }
            // on the shared screen every window fills its place; Fill is for this window on its own (not saved here)
            bool fill = hub.Shared || VdConfig.Current.SecondFill;
            if (win.Full != fill) win.SetFill(fill);
            Lead();
            double now = Now;
            if (now >= nextPlace)
            {
                nextPlace = now + 0.5;
                var own = Monitor();
                if (win.Full)
                {
                    if (hub.Placed && hubPlace is Rectangle at) win.Place(at);
                    else if (own != null) win.Place(Rect(own));
                }
                // a normal window dragged onto the game's monitor goes back once it's let go
                else if (own != null && !win.Moving && DeviceNow() == SecondScreenHub.GameDevice) win.MoveTo(Rect(own));
            }
            Clicks();
        }
        catch (Exception e) { Plugin.Log.Throttled("second screen failed: " + e.Message); }
    }

    private static double Now => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

    /// <summary>When this plugin leads the second screen (none of the others before it there): lay it out twice a second.</summary>
    private static void Lead()
    {
        double now = Now;
        if (now < nextLead) return;
        nextLead = now + 0.5;
        // also when it's the only one: a window hidden on its own still has its button
        if (!hub.Leads()) { hub.EndLead(); barShown = false; return; }
        var scr = Monitor();
        if (scr == null) { hub.EndLead(); barShown = false; return; }
        var b = scr.Bounds;
        rowNames = hub.Lead(scr.Device, b.X, b.Y, b.W, b.H, "right", true).ConvertAll(m => m.Name);
        barShown = IsOpen && hub.BarInWindow;
    }

    /// <summary>This window draws the row of plugin buttons (it leads, filling its place).</summary>
    private static volatile bool barShown;
    /// <summary>The windows on this plugin's monitor when it led last: the row there has their buttons only.</summary>
    private static List<string> rowNames = new List<string>();

    /// <summary>From the game screen's draw, every frame: the screens recorded again ten times a second for the window.</summary>
    public static void Draw()
    {
        if (!IsOpen) return;
        double now = Now;
        if (now - lastFrame < 0.1) return;
        lastFrame = now;
        try { Record(); }
        catch (Exception e) { Plugin.Log.Throttled("second screen drawing failed: " + e.Message); }
    }

    private static void Record()
    {
        int w = win.ClientW, h = win.ClientH;
        if (w < 40 || h < 40) return;
        var frame = new SecondWindow.Frame { Ops = new List<SecondOp>(512) };
        // the row of plugin buttons along the top while this window leads
        float top = 0;
        if (barShown && hub != null)
        {
            var bar = hub.Bar;
            var at = win.Where;
            var ms = hub.Members().FindAll(m => rowNames.Contains(m.Name));
            var local = new SecondScreenHub.Box(bar.X - at.X, bar.Y - at.Y, bar.W, bar.H);
            frame.Buttons = SecondScreenHub.Buttons(local, ms);
            frame.BarH = bar.H;
            top = bar.H;
        }
        float areaH = h - top;
        Desk.NextSecondFrame();
        var panels = Panels;
        placed.Clear();
        var seat = Desk.Seat();
        float aspect = w / Math.Max(1f, areaH);
        for (int k = 0; k < panels.Count && k < Slots; k++)
        {
            var p = panels[k];
            if (!p.On || p.App.Length == 0) continue;
            var fit = p.Copy();
            Hud.FitTo(fit, aspect);
            float ph = (float)Math.Round(fit.H * areaH), pw = (float)Math.Round(ph * fit.Aspect);
            float x0 = (float)Math.Round(fit.X * w), y0 = (float)Math.Round(top + fit.Y * areaH);
            if (pw < 16 || ph < 16) continue;
            placed.Add((k, x0, y0, pw, ph));
            if (seat == null) continue;
            frame.Ops.Add(new SecondOp { Kind = SecondOp.KindClip, X = x0, Y = y0, W = pw, H = ph });
            try { Desk.RecordSecond(k, p.App, x0, y0, pw, ph, frame.Ops); }
            catch (Exception e) { Plugin.Log.Throttled("second screen app " + p.App + " failed: " + e.Message); }
            frame.Ops.Add(new SecondOp { Kind = SecondOp.KindUnclip });
            frame.Screens.Add(new Rectangle((int)x0, (int)y0, (int)pw, (int)ph));
        }
        if (Frames.Color(VdConfig.Current.SecondFrame) is VRageMath.Color c) frame.Edge = System.Drawing.Color.FromArgb(Math.Max((int)c.A, 150), c.R, c.G, c.B);
        if (placed.Count == 0)
            frame.Message = panels.Count == 0 || panels.All(p => !p.On || p.App.Length == 0)
                ? "No screens yet: add them on the 2nd Screen tab of Virtual Displays' settings (Ctrl+Alt+V)."
                : "The screens are too small for this window.";
        else if (seat == null)
        {
            frame.Message = "Sit in a cockpit or seat: the screens read your ship from it.";
            foreach (var b in placed) frame.Empty.Add(new RectangleF(b.X, b.Y, b.W, b.H));
        }
        win.Show(frame);
    }

    /// <summary>The window's clicks and wheel (game thread): the row of buttons, else the screen under the mouse.</summary>
    private static void Clicks()
    {
        while (win.Inputs.TryDequeue(out var c))
        {
            if (barShown && hub != null && c.Button == 0 && c.Y < win.BarH)
            {
                var at = win.Where;
                hub.Click(at.X + c.X, at.Y + c.Y, hub.Bar);
                continue;
            }
            var seat = Desk.Seat();
            if (seat == null) continue;
            for (int i = placed.Count - 1; i >= 0; i--)
            {
                var b = placed[i];
                if (c.X < b.X || c.Y < b.Y || c.X >= b.X + b.W || c.Y >= b.Y + b.H) continue;
                var panels = Panels;
                if (b.K >= panels.Count) break;
                string app = panels[b.K].App;
                float x = c.X - b.X, y = c.Y - b.Y;
                int slot = Desk.SecondSlot + b.K;
                if (!Desk.IsOwn(app))
                {
                    // another plugin's app takes the wheel and clicks itself
                    if (c.Wheel != 0 && VdApi.HasWheel) VdApi.Wheel(seat, app, slot, Math.Max(-4, Math.Min(4, c.Wheel / 120.0)));
                    else if (c.Wheel == 0 && VdApi.HasClick) VdApi.Click(seat, app, slot, new VRageMath.Vector2(x / b.W, y / b.H), c.Button);
                }
                else if (c.Wheel != 0) Desk.SecondWheelAt(b.K, x, y)?.Invoke(Math.Sign(c.Wheel));
                else if (c.Button == 1) ShipNav.Back(seat, slot, app);
                else if (Desk.SecondZoneAt(b.K, x, y, out var zone)) zone.Press(seat);
                Desk.RedrawSecond(b.K);
                lastFrame = 0; // shown at once
                break;
            }
        }
    }

#endif

    /// <summary>
    /// Each monitor in use as laid out, for the settings tab: this window counted as on (and shown unless hidden) while its
    /// setting is still off, so its screens can be set up first. Empty when there is no monitor for it.
    /// </summary>
    public static List<SecondScreenHub.ScreenPreview> Previews()
    {
        if (hub == null || !HasMonitor) return new List<SecondScreenHub.ScreenPreview>();
        return hub.Previews(all =>
        {
            var me = all.Find(m => m.Name == HubName);
            if (me == null) return;
            me.Wanted = true;
            me.Shown = !hidden;
            me.Full = VdConfig.Current.SecondFill || all.Count(m => m.Wanted) > 1;
            me.Share = VdConfig.Current.SecondShare;
        });
    }

    /// <summary>Lay the screen out again at once (a window moved or sized in the settings).</summary>
    public static void Relayout()
    {
        nextLead = 0;
        nextPlace = 0;
        hub?.Replaced();
    }

    /// <summary>The other plugins' second screens, on or off, leader first.</summary>
    public static List<SecondScreenHub.Member> Others() => hub == null ? new List<SecondScreenHub.Member>() : hub.All().FindAll(m => m.Name != HubName);

#if !LINUX
    // ------------------------------------------------------------------ the window

    /// <summary>The window, on its own thread: paints the last frame it was given and queues its clicks for the game thread.</summary>
    private sealed class SecondWindow : Form
    {
        public sealed class Frame
        {
            public List<SecondOp> Ops;
            public List<SecondScreenHub.Button> Buttons;
            public int BarH;
            public string Message;
            public readonly List<RectangleF> Empty = new List<RectangleF>();
            /// <summary>Each screen drawn, and the colour of the frame round it (null: none).</summary>
            public readonly List<Rectangle> Screens = new List<Rectangle>();
            public System.Drawing.Color? Edge;
        }

        public struct Input { public int X, Y, Button, Wheel; }

        public readonly ConcurrentQueue<Input> Inputs = new ConcurrentQueue<Input>();
        private volatile Frame shown = new Frame { Ops = new List<SecondOp>() };
        private volatile int width, height, barH;
        private volatile bool gone, full, moving;
        private Rectangle place, where;
        private bool placing;
        private readonly Dictionary<(int, bool), Font> fonts = new Dictionary<(int, bool), Font>();

        public int ClientW => width;
        public int ClientH => height;
        public int BarH => barH;
        public bool Gone => gone;
        public bool Full => full;
        /// <summary>The player is dragging or sizing it (a normal window).</summary>
        public bool Moving => moving;
        /// <summary>Where it stands now (desktop pixels).</summary>
        public Rectangle Where { get { lock (this) return where; } }

        public SecondWindow(bool fill, Rectangle monitor)
        {
            Text = "Virtual Displays - second screen";
            BackColor = System.Drawing.Color.Black;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            full = fill;
            MinimumSize = new Size(240, 160);
            if (fill) { FormBorderStyle = FormBorderStyle.None; Bounds = monitor; }
            else { FormBorderStyle = FormBorderStyle.Sizable; Bounds = new Rectangle(monitor.X + 60, monitor.Y + 60, Math.Min(1280, monitor.Width - 120), Math.Min(800, monitor.Height - 120)); }
            HandleCreated += (s, e) => SecondScreenHub.TouchReady(this); // before Sized, which creates the handle
            Sized();
            FormClosed += (s, e) => gone = true;
            ResizeBegin += (s, e) => moving = true;
            ResizeEnd += (s, e) => moving = false;
            Resize += (s, e) => Sized();
            Move += (s, e) => Sized();
            MouseDown += (s, e) => Inputs.Enqueue(new Input { X = e.X, Y = e.Y, Button = e.Button == MouseButtons.Right ? 1 : e.Button == MouseButtons.Middle ? 2 : 0 });
            MouseWheel += (s, e) => Inputs.Enqueue(new Input { X = e.X, Y = e.Y, Wheel = e.Delta });
        }

        private void Sized()
        {
            width = ClientSize.Width; height = ClientSize.Height;
            var p = PointToScreen(Point.Empty);
            lock (this) where = new Rectangle(p.X, p.Y, ClientSize.Width, ClientSize.Height);
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ExStyle = SecondScreenHub.Listed(p.ExStyle, full); return p; }
        }

        // Fingers come as pointer messages, so Windows moves no mouse with them (the game would steer the ship by it):
        // a tap is a click, holding a right click, and dragging up or down turns the wheel.
        private const int TapSlop = 14, WheelStep = 40;
        private int finger = -1;
        private Point fingerAt, fingerFrom;
        private long fingerTicks;
        private bool dragged;

        protected override void WndProc(ref Message m)
        {
            if (SecondScreenHub.PointerMessage(this, ref m, Touch)) return;
            base.WndProc(ref m);
        }

        private void Touch(int id, SecondScreenHub.TouchKind kind, Point at)
        {
            if (kind == SecondScreenHub.TouchKind.Down)
            {
                if (finger >= 0) { dragged = true; return; } // a second finger: not a tap
                finger = id; fingerAt = fingerFrom = at; fingerTicks = DateTime.UtcNow.Ticks; dragged = false;
                return;
            }
            if (id != finger) return;
            if (kind == SecondScreenHub.TouchKind.Move)
            {
                if (!dragged && Math.Abs(at.X - fingerFrom.X) + Math.Abs(at.Y - fingerFrom.Y) < TapSlop) return;
                dragged = true;
                // the list follows the finger: down brings back what is above, as the wheel turned up does
                int steps = (at.Y - fingerAt.Y) / WheelStep;
                if (steps == 0) return;
                fingerAt.Y += steps * WheelStep;
                Inputs.Enqueue(new Input { X = fingerFrom.X, Y = fingerFrom.Y, Wheel = steps * 120 });
                return;
            }
            finger = -1;
            if (kind != SecondScreenHub.TouchKind.Up || dragged) return;
            bool held = DateTime.UtcNow.Ticks - fingerTicks > TimeSpan.TicksPerSecond * 6 / 10;
            Inputs.Enqueue(new Input { X = fingerFrom.X, Y = fingerFrom.Y, Button = held ? 1 : 0 });
        }

        /// <summary>Any thread: fill its place without a border, or be a normal window.</summary>
        public void SetFill(bool fill)
        {
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (full == fill) return;
                    full = fill;
                    if (full) { FormBorderStyle = FormBorderStyle.None; if (place.Width > 0) Bounds = place; }
                    else
                    {
                        FormBorderStyle = FormBorderStyle.Sizable;
                        var b = Bounds;
                        Bounds = new Rectangle(b.X + b.Width / 8, b.Y + b.Height / 8, b.Width * 3 / 4, b.Height * 3 / 4);
                    }
                    SecondScreenHub.Relist(this);
                }));
            }
            catch { }
        }

        /// <summary>Any thread: stand here (desktop pixels) while it fills its place.</summary>
        public void Place(Rectangle r)
        {
            if (placing) return;
            placing = true;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    placing = false;
                    place = r;
                    if (full && Bounds != r) Bounds = r;
                }));
            }
            catch { placing = false; }
        }

        /// <summary>Any thread: a normal window goes to the middle of this monitor, no bigger than it.</summary>
        public void MoveTo(Rectangle monitor)
        {
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (full || moving || WindowState == FormWindowState.Minimized) return;
                    bool max = WindowState == FormWindowState.Maximized;
                    if (max) WindowState = FormWindowState.Normal;
                    int w = Math.Min(Width, monitor.Width), h = Math.Min(Height, monitor.Height);
                    Bounds = new Rectangle(monitor.X + (monitor.Width - w) / 2, monitor.Y + (monitor.Height - h) / 2, w, h);
                    if (max) WindowState = FormWindowState.Maximized;
                }));
            }
            catch { }
        }

        /// <summary>Any thread: paint this frame next.</summary>
        public void Show(Frame f)
        {
            shown = f;
            barH = f.Buttons != null ? f.BarH : 0;
            try { BeginInvoke(new Action(Invalidate)); } catch { }
        }

        public void Shut()
        {
            gone = true;
            try { BeginInvoke(new Action(Close)); } catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            foreach (var f in fonts.Values) f.Dispose();
            fonts.Clear();
        }

        private Font FontFor(float px, bool mono)
        {
            int size = Math.Max(4, (int)Math.Round(px * 0.72f));
            if (!fonts.TryGetValue((size, mono), out var f))
            {
                f = new Font(mono ? "Consolas" : "Segoe UI", size, GraphicsUnit.Pixel);
                fonts[(size, mono)] = f;
            }
            return f;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var f = shown;
            var clips = new Stack<GraphicsState>();
            foreach (var op in f.Ops)
            {
                try
                {
                    switch (op.Kind)
                    {
                        case SecondOp.KindClip:
                            clips.Push(g.Save());
                            g.SetClip(new RectangleF(op.X, op.Y, op.W, op.H), CombineMode.Intersect);
                            break;
                        case SecondOp.KindUnclip:
                            if (clips.Count > 0) g.Restore(clips.Pop());
                            break;
                        case SecondOp.KindText: PaintText(g, op); break;
                        default: PaintShape(g, op); break;
                    }
                }
                catch { }
            }
            while (clips.Count > 0) g.Restore(clips.Pop());
            // screens waiting for a seat: their outline
            using (var pen = new Pen(System.Drawing.Color.FromArgb(90, 255, 176, 0), 1))
                foreach (var r in f.Empty) g.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
            // the borders: round each screen, then the window's own, the same as the other plugins' windows
            if (f.Edge is System.Drawing.Color edge)
                foreach (var r in f.Screens) SecondScreenHub.DrawFrame(g, r, edge, System.Drawing.Color.FromArgb(edge.A * 2 / 5, edge), 2);
            int top = f.Buttons != null ? f.BarH : 0;
            SecondScreenHub.DrawFrame(g, new Rectangle(0, top, ClientSize.Width, ClientSize.Height - top));
            if (f.Buttons != null)
            {
                SecondScreenHub.DrawBarBack(g, new Rectangle(0, 0, ClientSize.Width, top));
                foreach (var b in f.Buttons) SecondScreenHub.DrawButton(g, b);
            }
            if (!string.IsNullOrEmpty(f.Message))
            {
                using var font = new Font("Segoe UI", Math.Max(12, Math.Min(26, ClientSize.Height / 40f)), GraphicsUnit.Pixel);
                using var brush = new SolidBrush(System.Drawing.Color.FromArgb(200, 255, 200, 120));
                var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(f.Message, font, brush, new RectangleF(20, 20, ClientSize.Width - 40, ClientSize.Height - 40), fmt);
            }
        }

        private static System.Drawing.Color C(uint argb) => System.Drawing.Color.FromArgb(unchecked((int)argb));

        private static void PaintShape(Graphics g, SecondOp op)
        {
            using var b = new SolidBrush(C(op.Argb));
            if (op.Shape == SecondOp.Square && op.Rot == 0) { g.FillRectangle(b, op.X, op.Y, op.W, op.H); return; }
            var st = g.Save();
            g.TranslateTransform(op.X + op.W / 2, op.Y + op.H / 2);
            if (op.Rot != 0) g.RotateTransform(op.Rot * 180f / (float)Math.PI);
            float w = op.W, h = op.H;
            switch (op.Shape)
            {
                case SecondOp.Square: g.FillRectangle(b, -w / 2, -h / 2, w, h); break;
                case SecondOp.Circle: g.FillEllipse(b, -w / 2, -h / 2, w, h); break;
                case SecondOp.Ring: using (var p = new Pen(C(op.Argb), Math.Max(1, Math.Min(w, h) / 16))) g.DrawEllipse(p, -w / 2, -h / 2, w, h); break;
                case SecondOp.Triangle: g.FillPolygon(b, new[] { new PointF(0, -h / 2), new PointF(w / 2, h / 2), new PointF(-w / 2, h / 2) }); break;
                default: g.FillPolygon(b, new[] { new PointF(-w / 2, -h / 2), new PointF(-w / 2, h / 2), new PointF(w / 2, h / 2) }); break;
            }
            g.Restore(st);
        }

        /// <summary>Text at its top-left, as tall as the game's line and squeezed or stretched to the game font's width, so it lines up.</summary>
        private void PaintText(Graphics g, SecondOp op)
        {
            if (op.H < 3) return;
            var font = FontFor(op.H, op.Mono);
            using var b = new SolidBrush(C(op.Argb));
            var size = g.MeasureString(op.Text, font, PointF.Empty, StringFormat.GenericTypographic);
            float sx = size.Width > 1 && op.W > 1 ? Math.Max(0.6f, Math.Min(1.6f, op.W / size.Width)) : 1;
            float dy = (op.H - size.Height) / 2;
            if (Math.Abs(sx - 1) < 0.03f) { g.DrawString(op.Text, font, b, op.X, op.Y + dy, StringFormat.GenericTypographic); return; }
            var st = g.Save();
            g.TranslateTransform(op.X, op.Y + dy);
            g.ScaleTransform(sx, 1);
            g.DrawString(op.Text, font, b, 0, 0, StringFormat.GenericTypographic);
            g.Restore(st);
        }
    }
#endif
}
