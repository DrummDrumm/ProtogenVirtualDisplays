using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox.Definitions;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Character;
using Sandbox.Game.Entities.Cube;
using Sandbox.Game.GameSystems;
using Sandbox.Game.GameSystems.Chat;
using Sandbox.Game.Gui;
using Sandbox.Game.World;
using Sandbox.ModAPI.Ingame;
using VRage.Game;
using VRageMath;
using static ProtogenVirtualDisplays.ReactorApp;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// The comms console, after the communications screens in The Expanse: the ship's transmitters (radio antennas, laser
/// antennas, beacons) on a patch bay with their broadcast range, the signals the ship can hear (other antennas and
/// beacons in range, with distance and relation), the chat traffic, and a terminal log of what changed (signals found
/// and lost, transmitters switched, laser links, docking, hull damage, messages). Read only: nothing is switched or sent.
/// On a virtual screen the mouse picks which messages and signals are listed, and the wheel scrolls the lists.
/// </summary>
internal static class CommsConsole
{
    // ------------------------------------------------------------------ reading

    internal sealed class Tx
    {
        public MyCubeBlock B;
        /// <summary>0 radio antenna, 1 laser antenna, 2 beacon.</summary>
        public int Kind;
        public string Name = "", Code = "", Link;
        public bool On, Functional, Broadcasting, LastBroadcasting, Seen;
        public float Radius, Max;
        public MyLaserAntennaStatus Laser, LastLaser;
    }

    internal sealed class Sig
    {
        public long Id;
        /// <summary>Where it broadcasts from (the nearest of its broadcasters).</summary>
        public Vector3D Pos;
        public string Name = "", Code = "";
        public double Dist;
        /// <summary>0 friendly, 1 neutral, 2 hostile.</summary>
        public int Rel;
        /// <summary>"ANT", "BCN" or "SUIT".</summary>
        public string Kind = "ANT";
    }

    internal sealed class Msg
    {
        public DateTime At;
        public string From = "", Text = "", Channel = "";
        public bool Out;
        /// <summary>Docking Control calls: 1 good, 2 warning.</summary>
        public int Level;
    }

    internal sealed class Line
    {
        public string Text;
        public int Col;   // 0 normal, 1 bright, 2 warning, 3 bad
        public Line(string t, int c) { Text = t; Col = c; }
    }

    internal sealed class Data
    {
        public double ListsAt = -100, ReadAt = -100, SigAt = -100, ChatAt = -100;
        public bool Started;
        public string Ship = "", Id = "";
        public readonly List<Tx> Txs = new List<Tx>();
        public readonly List<MyCubeBlock> Connectors = new List<MyCubeBlock>();
        public readonly List<Sig> Sigs = new List<Sig>();
        public readonly HashSet<long> SigIds = new HashSet<long>();
        public readonly List<Msg> Chat = new List<Msg>();
        public readonly List<Line> Log = new List<Line>();
        public int[] RelCount = new int[3], ChanCount = new int[3];
        public int Broadcasting, Receiving, Blocks = -1;
        public float Range;
        public string Docked;
        public DateTime LastMsg = DateTime.MinValue;
        /// <summary>The pop-up: a new incoming message or a hostile signal, and when it came.</summary>
        public string PopTitle, PopType, PopFrom, PopText;
        public double PopAt = -100;
        public bool PopBad;
    }

    /// <summary>What one screen's lists show: which channel and relation (-1 all), and how many rows they're scrolled by.</summary>
    internal sealed class View
    {
        public int Channel = -1, Relation = -1, ChatTop, SigTop, LogUp;
        /// <summary>The newest message when last drawn: later ones don't move a scrolled list.</summary>
        public DateTime Newest;
    }

    /// <summary>The view of the virtual screen being drawn; null (an LCD): everything, from the top.</summary>
    private static View Shown => ScreenUi.Now?.Comms;

    internal static readonly Dictionary<long, Data> ships = new Dictionary<long, Data>();

    public static Data Read(MyCubeGrid grid)
    {
        if (!ships.TryGetValue(grid.EntityId, out var d))
        {
            if (ships.Count > 16) ships.Clear();
            ships[grid.EntityId] = d = new Data();
        }
        double now = Now;
        if (now - d.ListsAt > 5)
        {
            d.ListsAt = now;
            try { Lists(d, grid); }
            catch (Exception e) { Plugin.Log.Throttled("comms: block list failed: " + e.Message); }
            d.ReadAt = -100;
        }
        if (now - d.ReadAt > 1)
        {
            d.ReadAt = now;
            try { Blocks(d, grid); }
            catch (Exception e) { Plugin.Log.Throttled("comms: reading the transmitters failed: " + e.Message); }
        }
        if (now - d.SigAt > 2)
        {
            d.SigAt = now;
            try { Signals(d, grid, now); }
            catch (Exception e) { Plugin.Log.Throttled("comms: reading the signals failed: " + e.Message); }
        }
        if (now - d.ChatAt > 1)
        {
            d.ChatAt = now;
            try { Chat(d, now); }
            catch (Exception e) { Plugin.Log.Throttled("comms: reading the chat failed: " + e.Message); }
        }
        if (!d.Started)
        {
            d.Started = true;
            Add(d, "Linking ship antenna array...OK", 0);
            Add(d, "Authorization...OK", 0);
            Add(d, "Ship communication system online.", 1);
        }
        return d;
    }

    private static IEnumerable<MyCubeGrid> Group(MyCubeGrid grid) => MyCubeGridGroups.Static.Mechanical.GetGroup(grid)?.Nodes.Select(n => n.NodeData) ?? new[] { grid };

    private static string Name(MyCubeBlock b) => (b as MyTerminalBlock)?.CustomName?.ToString() ?? b.DisplayNameText ?? "";

    private static void Lists(Data d, MyCubeGrid grid)
    {
        var old = d.Txs.ToDictionary(t => t.B.EntityId);
        d.Txs.Clear(); d.Connectors.Clear();
        foreach (var g in Group(grid))
            foreach (var b in g.GetFatBlocks())
            {
                int kind = b is MyRadioAntenna ? 0 : b is MyLaserAntenna ? 1 : b is MyBeacon ? 2 : -1;
                if (b is IMyShipConnector) d.Connectors.Add(b);
                if (kind < 0) continue;
                if (!old.TryGetValue(b.EntityId, out var t)) t = new Tx { B = b };
                t.Kind = kind;
                d.Txs.Add(t);
            }
        d.Txs.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : string.CompareOrdinal(Name(a.B), Name(b.B)));
        int[] n = new int[3];
        foreach (var t in d.Txs) t.Code = "RLB"[t.Kind] + (++n[t.Kind]).ToString();
        long id = Math.Abs(grid.EntityId) % 10000000000L;
        d.Id = (id / 10000000).ToString("000") + "." + (id / 10000 % 1000).ToString("000") + "." + (id % 10000).ToString("0000");
    }

    private static readonly string[] LaserText = { "IDLE", "ROTATING", "SEARCHING", "CONNECTING", "LINKED", "OUT OF RANGE" };

    private static void Blocks(Data d, MyCubeGrid grid)
    {
        d.Ship = (grid.DisplayName ?? "SHIP").ToUpperInvariant();
        d.Broadcasting = d.Receiving = 0; d.Range = 0;
        foreach (var t in d.Txs)
        {
            var b = t.B;
            if (b == null || b.Closed) continue;
            t.Name = Name(b).ToUpperInvariant();
            t.Functional = b.IsFunctional;
            t.On = b is IMyFunctionalBlock fb && fb.Enabled;
            bool live = t.On && t.Functional;
            t.Link = null;
            if (b is MyRadioAntenna ra)
            {
                var ia = (IMyRadioAntenna)ra;
                t.Radius = ia.Radius;
                t.Max = (b.BlockDefinition as MyRadioAntennaDefinition)?.MaxBroadcastRadius ?? t.Radius;
                t.Broadcasting = live && ia.EnableBroadcasting;
                if (live) d.Receiving++;
            }
            else if (b is MyBeacon be)
            {
                t.Radius = ((IMyBeacon)be).Radius;
                t.Max = (b.BlockDefinition as MyBeaconDefinition)?.MaxBroadcastRadius ?? t.Radius;
                t.Broadcasting = live;
            }
            else if (b is MyLaserAntenna la)
            {
                var il = (IMyLaserAntenna)la;
                t.Laser = live ? il.Status : MyLaserAntennaStatus.Idle;
                t.Radius = il.Range;
                t.Max = (b.BlockDefinition as MyLaserAntennaDefinition)?.MaxRange ?? -1;
                if (t.Max <= 0) t.Max = t.Radius > 0 ? t.Radius : 1;
                t.Broadcasting = live && t.Laser == MyLaserAntennaStatus.Connected;
                if (t.Broadcasting) t.Link = la.GetOther()?.CubeGrid?.DisplayName?.ToUpperInvariant();
                if (t.Seen && t.Laser != t.LastLaser)
                {
                    if (t.Laser == MyLaserAntennaStatus.Connected) Add(d, t.Code + " laser link up" + (t.Link != null ? ": " + t.Link : ""), 1);
                    else if (t.LastLaser == MyLaserAntennaStatus.Connected) Add(d, t.Code + " laser link lost", 2);
                    else if (t.Laser == MyLaserAntennaStatus.OutOfRange) Add(d, t.Code + " laser target out of range", 2);
                }
                t.LastLaser = t.Laser;
            }
            if (t.Seen && t.Broadcasting != t.LastBroadcasting && t.Kind != 1)
                Add(d, t.Broadcasting ? t.Code + " " + Short(t.Name, 16) + " broadcasting, " + Dist(t.Radius) : t.Code + " " + Short(t.Name, 16) + " silent", t.Broadcasting ? 0 : 2);
            t.LastBroadcasting = t.Broadcasting;
            t.Seen = true;
            if (t.Broadcasting) { d.Broadcasting++; if (t.Kind != 1) d.Range = Math.Max(d.Range, t.Radius); }
        }
        // docking
        string docked = null;
        foreach (var c in d.Connectors)
            if (!c.Closed && c is IMyShipConnector sc && sc.Status == MyShipConnectorStatus.Connected && sc.OtherConnector is MyCubeBlock oc && !Group(grid).Contains(oc.CubeGrid))
            { docked = (oc.CubeGrid.DisplayName ?? "STATION").ToUpperInvariant(); break; }
        if (d.Blocks >= 0 && docked != d.Docked) Add(d, docked != null ? "Docked to " + Short(docked, 24) : "Undocked from " + Short(d.Docked ?? "", 24), 1);
        d.Docked = docked;
        // hull damage: blocks lost
        int blocks = Group(grid).Sum(g => g.BlocksCount);
        if (d.Blocks >= 0 && blocks < d.Blocks) Add(d, "HULL DAMAGE: " + (d.Blocks - blocks) + " block" + (d.Blocks - blocks == 1 ? "" : "s") + " lost", 3);
        d.Blocks = blocks;
    }

    private static int Rel(MyRelationsBetweenPlayerAndBlock r) =>
        r == MyRelationsBetweenPlayerAndBlock.Owner || r == MyRelationsBetweenPlayerAndBlock.FactionShare || r == MyRelationsBetweenPlayerAndBlock.Friends ? 0 :
        r == MyRelationsBetweenPlayerAndBlock.Enemies ? 2 : 1;

    internal static readonly HashSet<MyDataBroadcaster> heard = new HashSet<MyDataBroadcaster>();

    private static void Signals(Data d, MyCubeGrid grid, double now)
    {
        long me = MySession.Static?.LocalPlayerId ?? 0;
        var mine = new HashSet<MyCubeGrid>(Group(grid));
        heard.Clear();
        MyAntennaSystem.Static?.GetAllRelayedBroadcasters(grid, me, false, heard);
        var pos = grid.PositionComp.WorldVolume.Center;
        var byId = new Dictionary<long, Sig>();
        foreach (var b in heard)
        {
            if (b?.Entity == null || b.Closed) continue;
            if (b.Entity is MyCubeBlock cb && mine.Contains(cb.CubeGrid)) continue;
            if (b.Entity == MySession.Static?.LocalCharacter) continue;
            var info = b.Info;
            if (info.EntityId == 0 || mine.Any(g => g.EntityId == info.EntityId)) continue;
            double dist = Vector3D.Distance(pos, b.BroadcastPosition);
            if (byId.TryGetValue(info.EntityId, out var s)) { if (dist < s.Dist) { s.Dist = dist; s.Pos = b.BroadcastPosition; } continue; }
            int rel;
            if (b.Entity is MyCubeBlock blk) rel = Rel(blk.GetUserRelationToOwner(me, MyRelationsBetweenPlayerAndBlock.Neutral));
            else rel = b.Owner == 0 ? 1 : Rel(MyIDModule.GetRelationPlayerBlock(b.Owner, me, MyOwnershipShareModeEnum.None, MyRelationsBetweenPlayerAndBlock.Neutral, MyRelationsBetweenFactions.Neutral));
            if (b.Owner == me && me != 0) rel = 0;
            long aid = Math.Abs(b.AntennaEntityId) % 10000000000L;
            byId[info.EntityId] = new Sig
            {
                Id = info.EntityId,
                Name = (info.Name ?? "UNKNOWN").ToUpperInvariant(),
                Code = (aid / 10000000).ToString("000") + "." + (aid / 10000 % 1000).ToString("000") + "." + (aid % 10000).ToString("0000"),
                Dist = dist, Rel = rel, Pos = b.BroadcastPosition,
                Kind = b.Entity is MyCharacter ? "SUIT" : b.IsBeacon ? "BCN" : "ANT",
            };
        }
        heard.Clear();
        bool first = d.SigIds.Count == 0 && d.Sigs.Count == 0 && now < d.ListsAt + 3 && !d.Log.Any(l => l.Text.StartsWith("Signals"));
        // found and lost
        foreach (var s in byId.Values)
            if (!d.SigIds.Contains(s.Id) && !first)
            {
                Add(d, "Signal acquired: " + Short(s.Name, 20) + " " + Dist(s.Dist) + (s.Rel == 2 ? " HOSTILE" : ""), s.Rel == 2 ? 3 : 0);
                if (s.Rel == 2) Pop(d, "SIGNAL ACQUIRED", s.Kind == "BCN" ? "BEACON" : s.Kind == "SUIT" ? "SUIT ANTENNA" : "RADIO", s.Name, "HOSTILE  //  " + Dist(s.Dist), true, now);
            }
        foreach (var old in d.Sigs)
            if (!byId.ContainsKey(old.Id)) Add(d, "Signal lost: " + Short(old.Name, 24), 0);
        d.Sigs.Clear(); d.Sigs.AddRange(byId.Values);
        d.Sigs.Sort((a, b) => a.Rel != b.Rel ? b.Rel.CompareTo(a.Rel) : a.Dist.CompareTo(b.Dist));
        d.SigIds.Clear();
        foreach (var s in d.Sigs) d.SigIds.Add(s.Id);
        Array.Clear(d.RelCount, 0, 3);
        foreach (var s in d.Sigs) d.RelCount[s.Rel]++;
        if (first) Add(d, "Signals: " + d.Sigs.Count + " in range", 0);
    }

    /// <summary>The messages kept to scroll back through.</summary>
    private const int Keep = 200;

    /// <summary>A message's button: 0 global, 1 faction, 2 private, -1 none (Docking Control's calls).</summary>
    private static int ChannelOf(Msg m) => m.Channel == "DOCK" ? -1 : m.Channel == "FACTION" ? 1 : m.Channel == "PRIVATE" ? 2 : 0;

    private static List<MyUnifiedChatItem> history = new List<MyUnifiedChatItem>();

    private static void Chat(Data d, double now)
    {
        var session = MySession.Static;
        if (session == null) return;
        long me = session.LocalPlayerId;
        string myName = session.LocalHumanPlayer?.DisplayName ?? "";
        var msgs = new List<Msg>();
        history.Clear();
        var hist = session.ChatSystem?.ChatHistory;
        hist?.GetCompleteHistory(ref history);
        // plus what a chat filter kept out of the game's history: the screens show every message, the HUD stays filtered
        ChatLog.AddMissing(history);
        foreach (var it in history)
        {
            if (it == null || string.IsNullOrEmpty(it.Text)) continue;
            string from = !string.IsNullOrEmpty(it.CustomAuthor) ? it.CustomAuthor : session.Players.TryGetIdentity(it.SenderId)?.DisplayName ?? "SERVER";
            string ch = it.Channel == ChatChannel.Faction ? "FACTION" : it.Channel == ChatChannel.Private ? "PRIVATE" : it.Channel == ChatChannel.ChatBot ? "BOT" : "GLOBAL";
            msgs.Add(new Msg { At = it.Timestamp, From = from, Text = it.Text, Channel = ch, Out = it.SenderId == me && me != 0 && string.IsNullOrEmpty(it.CustomAuthor) });
        }
        history.Clear();
        if (msgs.Count == 0 && MyHud.Chat?.Messages != null)
            foreach (var it in MyHud.Chat.Messages)
                if (it != null && !string.IsNullOrEmpty(it.Message))
                    msgs.Add(new Msg { At = it.Timestamp.ToUniversalTime(), From = string.IsNullOrEmpty(it.Sender) ? "SERVER" : it.Sender, Text = it.Message, Channel = "GLOBAL", Out = it.Sender == myName && myName != "" });
        // Docking Control's radio calls (Docking Solutions) on their own DOCK channel; with its "Panel + chat" setting the
        // same call is in the chat too, so that copy goes
        foreach (var c in DockingLink.ControlCalls())
        {
            msgs.RemoveAll(m => m.Channel != "DOCK" && m.Text == c.Text && string.Equals(m.From, c.From, StringComparison.OrdinalIgnoreCase));
            msgs.Add(new Msg { At = c.At, From = c.From, Text = c.Text, Channel = "DOCK", Out = c.Pilot, Level = c.Level });
        }
        msgs.Sort((a, b) => b.At.CompareTo(a.At));
        if (msgs.Count > Keep) msgs.RemoveRange(Keep, msgs.Count - Keep);
        // new since last read
        bool firstRead = d.LastMsg == DateTime.MinValue;
        for (int i = msgs.Count - 1; i >= 0; i--)
        {
            var m = msgs[i];
            if (m.At <= d.LastMsg) continue;
            if (!firstRead)
            {
                Add(d, (m.Out ? "MSG sent [" : "MSG from " + Short(m.From, 16) + " [") + m.Channel + "]", m.Out ? 0 : 1);
                if (!m.Out) Pop(d, m.Channel == "DOCK" ? "DOCKING CONTROL" : "INCOMING MESSAGE", m.Channel, m.From, m.Text, false, now);
            }
        }
        if (msgs.Count > 0 && msgs[0].At > d.LastMsg) d.LastMsg = msgs[0].At;
        else if (firstRead) d.LastMsg = DateTime.UtcNow; // the game's chat history is stamped in UTC
        d.Chat.Clear(); d.Chat.AddRange(msgs);
        Array.Clear(d.ChanCount, 0, 3);
        foreach (var m in msgs) if (ChannelOf(m) is int ch && ch >= 0) d.ChanCount[ch]++;
    }

    private static void Pop(Data d, string title, string type, string from, string text, bool bad, double now)
    {
        d.PopTitle = title; d.PopType = type; d.PopFrom = from.ToUpperInvariant(); d.PopText = text; d.PopBad = bad; d.PopAt = now;
    }

    private static void Add(Data d, string text, int col)
    {
        d.Log.Add(new Line(DateTime.Now.ToString("HH:mm:ss", ReactorApp.C) + " " + text, col));
        if (d.Log.Count > 60) d.Log.RemoveRange(0, d.Log.Count - 60);
    }

    // ------------------------------------------------------------------ drawing

    private static readonly Color Bg = new Color(7, 12, 30), C = new Color(130, 205, 240), CM = new Color(70, 120, 170), CD = new Color(30, 50, 85);
    private static readonly Color Wh = new Color(225, 235, 245), Btn = new Color(60, 150, 200), KeyOn = new Color(30, 70, 110), KeyOff = new Color(12, 22, 46);
    private static readonly Color SwOn = new Color(40, 100, 140), Amb = new Color(240, 170, 70), Bad = new Color(255, 100, 80), Grn = new Color(110, 220, 140);
    private static readonly Color PopBg = new Color(200, 205, 212), PopInk = new Color(25, 30, 40), PopMid = new Color(45, 55, 75);

    private static string Short(string s, int n) => s == null ? "" : s.Length > n ? s.Substring(0, Math.Max(1, n - 1)) + "." : s;

    private static string Dist(double m) => m < 0 ? "--" : m >= 1000 ? (m / 1000).ToString(m < 100000 ? "0.0" : "0", ReactorApp.C) + " km" : m.ToString("0", ReactorApp.C) + " m";

    private static Pen Fit(IPaint p, float x0, float y0, float W, float H, float dw, float dh)
    {
        float k = Math.Min(W / dw, H / dh);
        return new Pen { P = p, K = k, X = x0 + (W - dw * k) / 2, Y = y0 + (H - dh * k) / 2, MaxY = dh };
    }

    private static void Header(Pen pen, float x0, float x1, float y, string code, string title)
    {
        pen.Text(code, x0, y - 12, 7, CM);
        pen.Line(x0, y, x1, y, 1, CM); pen.Line(x0, y, x0 + (x1 - x0) * 0.6f, y, 2, C);
        if (title != null) pen.Text(title, x0, y + 4, 10, C, Align.Left, false);
    }

    /// <summary>A key: a box with its bottom-right corner cut.</summary>
    private static void Key(Pen pen, float x, float y, float w, float h, bool on, Color? edge = null)
    {
        var e = edge ?? (on ? C : CM);
        pen.Rect(x, y, w, h - 8, on ? KeyOn : KeyOff);
        pen.Rect(x, y + h - 8, w - 8, 8, on ? KeyOn : KeyOff);
        pen.Line(x, y, x + w, y, 1.2f, e); pen.Line(x, y, x, y + h, 1.2f, e);
        pen.Line(x + w, y, x + w, y + h - 8, 1.2f, e); pen.Line(x, y + h, x + w - 8, y + h, 1.2f, e);
        pen.Line(x + w - 8, y + h, x + w, y + h - 8, 1.2f, e);
    }

    private static void Switch(Pen pen, float x, float y, bool on, string label = null)
    {
        if (on) pen.Rect(x, y, 24, 16, SwOn);
        pen.Box(x, y, x + 24, y + 16, 1, on ? C : CM);
        pen.Text(label ?? (on ? "ON" : "OFF"), x + 12, y + 4, 7, on ? Wh : CM, Align.Center);
    }

    private static void Chip(Pen pen, float x, float y, float w, string s, bool lit, Color? col = null)
    {
        pen.Box(x - 4, y - 4, x + w + 4, y + 28, 1, CM);
        pen.Rect(x, y, w, 24, lit ? (col ?? Btn) : KeyOff);
        pen.Text(s, x + w / 2, y + 7, 10, lit ? Wh : CM, Align.Center, false);
    }

    /// <summary>A chip that picks what a list shows: lit when it has any, or, once one is picked, only that one, framed.</summary>
    private static void Pick(Pen pen, float x, float y, float w, string s, int count, int i, int picked, Action press, Color? col = null)
    {
        Chip(pen, x, y, w, s + " " + count, picked < 0 ? count > 0 : picked == i, col);
        if (picked == i) pen.Box(x - 4, y - 4, x + w + 4, y + 28, 2, Wh);
        (pen.P as Cockpit.IZones)?.Press(pen.X + (x - 4) * pen.K, pen.Y + (y - 4) * pen.K, (w + 8) * pen.K, 32 * pen.K, press);
    }

    /// <summary>The wheel over this part of the console.</summary>
    private static void Wheel(Pen pen, float x0, float y0, float x1, float y1, Action<int> turn) =>
        (pen.P as Cockpit.IZones)?.Wheel(pen.X + x0 * pen.K, pen.Y + y0 * pen.K, (x1 - x0) * pen.K, (y1 - y0) * pen.K, turn);

    /// <summary>A list's first row, kept on the list.</summary>
    private static int Top(int top, int count, int rows) => Math.Max(0, Math.Min(count - rows, top));

    /// <summary>The comms console into W x H.</summary>
    public static void Draw(IPaint p, Data d, float x0, float y0, float W, float H, double t)
    {
        p.Rect(x0, y0, W, H, Bg);
        if (W >= H * 1.5f)
        {
            var pen = Fit(p, x0, y0, W, H, 1280, 500);
            Channels(pen, d, 30, t);
            pen.Line(352, 20, 352, 490, 1, CD);
            Terminal(pen, d, 360, 860, 24, 490, t);
            pen.Line(868, 20, 868, 490, 1, CD);
            Traffic(pen, d, 880, 1250, 24, 6);
            Signals(pen, d, 880, 1250, 262, 5);
        }
        else
        {
            var pen = Fit(p, x0, y0, W, H, 660, 1000);
            Channels(pen, d, 20, t);
            pen.Line(346, 20, 346, 480, 1, CD);
            Terminal(pen, d, 356, 640, 24, 480, t);
            Traffic(pen, d, 20, 640, 520, 8);
            Signals(pen, d, 20, 640, 796, 5);
        }
    }

    // ---- left column: transmitters, patch bay, scan, ship id, broadcast range

    private static void Channels(Pen pen, Data d, float x0, double t)
    {
        Header(pen, x0, x0 + 310, 24, "CH-01A0421", "COMMUNICATION CHANNELS");
        // a key per transmitter, lit while it broadcasts (laser antennas while linked)
        // only the ship's transmitters (one blank key when it has none)
        for (int i = 0; i < Math.Max(1, Math.Min(8, d.Txs.Count)); i++)
        {
            float x = x0 + 10 + (i % 4) * 42, y = 62 + (i / 4) * 54;
            var tx = i < d.Txs.Count ? d.Txs[i] : null;
            bool on = tx != null && tx.Broadcasting;
            Key(pen, x, y, 36, 38, on, tx != null && !tx.Functional ? Bad : (Color?)null);
            if (tx != null) ScreenUi.Opens(pen, x, y, 36, 38, Cat.Comms);
            pen.Text(tx?.Code ?? "--", x + 18, y + 9, 12, on ? Wh : tx != null ? C : CD, Align.Center, false);
        }
        if (d.Txs.Count > 8) pen.Text("+" + (d.Txs.Count - 8), x0 + 182, 152, 7, CM);
        // patch bay: the first four transmitters, wired to their band
        float sx = x0 + 216, bx = x0 + 286;
        pen.Text("TX FEED", sx, 44, 7, CM); pen.Text("BAND", bx, 44, 7, CM);
        bool[] band = new bool[4];
        foreach (var tx in d.Txs) if (tx.Broadcasting) band[tx.Kind] = true;
        band[3] = d.Receiving > 0;
        string[] bands = { "RAD", "LAS", "BCN", "RCV" };
        for (int i = 0; i < 4; i++)
        {
            float y = 62 + i * 30;
            Switch(pen, bx, y, band[i], band[i] ? bands[i] : bands[i]);
            if (i >= d.Txs.Count) continue;
            var tx = d.Txs[i];
            Switch(pen, sx, y, tx.Broadcasting);
            ScreenUi.Opens(pen, sx, y, 24, 16, Cat.Comms);
            pen.Text(Short(tx.Name, 9), sx - 4, y + 4, 7, tx.Functional ? CM : Bad, Align.Right);
            pen.Line(sx + 25, y + 8, bx - 1, 70 + tx.Kind * 30, 1.2f, tx.Broadcasting ? C : CD);
            // a radio antenna also receives
            if (tx.Kind == 0 && tx.On && tx.Functional) pen.Line(sx + 25, y + 8, bx - 1, 70 + 3 * 30, 1, CM);
        }
        // scan dial: sweeps while a radio antenna listens; the arc is the share of signals that are hostile
        float cx = x0 + 262, cy = 210;
        pen.Ring(cx, cy, 20, 2, C, Bg); pen.Ring(cx, cy, 13, 1.5f, C, Bg);
        pen.Dot(cx, cy, 6, SwOn);
        for (int k = 0; k < 12; k++)
        {
            double a = MathHelper.ToRadians(k * 30);
            float r1 = k % 3 == 0 ? 29 : 27;
            pen.Line(cx + 25 * (float)Math.Cos(a), cy + 25 * (float)Math.Sin(a), cx + r1 * (float)Math.Cos(a), cy + r1 * (float)Math.Sin(a), 1, CM);
        }
        if (d.Receiving > 0)
        {
            float a0 = (float)(t * 90 % 360);
            pen.Arc(cx, cy, 20, a0, a0 + 130, 3, Wh);
        }
        if (d.RelCount[2] > 0) pen.Arc(cx, cy, 13, -90, -90 + 360f * d.RelCount[2] / Math.Max(1, d.Sigs.Count), 2.5f, Bad);
        pen.Text("SCAN", cx + 30, cy + 12, 7, CM);
        Chip(pen, x0 + 14, 198, 178, d.Receiving > 0 ? "SIGNALS IN RANGE  " + d.Sigs.Count : "RECEIVER OFF", d.Receiving > 0 && d.Sigs.Count > 0, d.RelCount[2] > 0 ? new Color(150, 60, 50) : (Color?)null);

        // ship id keypad: the keys of the ship's ID light one after another
        Header(pen, x0, x0 + 310, 254, "CH-01A0044", "SHIP ID  " + d.Id);
        string digits = d.Id.Replace(".", "");
        char lit = digits.Length > 0 ? digits[(int)(t * 1.5) % digits.Length] : ' ';
        string[][] keys = { new[] { "*", "**", "***", "****" }, new[] { "7", "8", "9" }, new[] { "4", "5", "6" }, new[] { "1", "2", "3", "R1" }, new[] { "0", "ENTER" } };
        for (int r = 0; r < keys.Length; r++)
            for (int c = 0; c < keys[r].Length; c++)
            {
                string k = keys[r][c];
                float x = x0 + 8 + c * 34, y = 280 + r * 32, w = k == "ENTER" ? 66 : 30;
                bool on = k.Length == 1 && k[0] == lit || r == 0 && c < d.Broadcasting || k == "R1" && d.Receiving > 0 || k == "ENTER" && d.Broadcasting > 0;
                Key(pen, x, y, w, 28, on);
                pen.Text(k, x + w / 2, y + 8, 10, on ? Wh : k == "ENTER" || k == "R1" ? Wh : C, Align.Center, false);
            }
        pen.Rect(x0 + 110, 312, 26, 54, KeyOff); pen.Box(x0 + 110, 312, x0 + 136, 366, 1, CM);
        for (int i = 0; i < 5; i++) pen.Text("RESET"[i].ToString(), x0 + 123, 315 + i * 10, 8, C, Align.Center, false);

        // broadcast range: radio antennas and beacons, range against the most they can do
        pen.Text("BROADCAST RANGE", x0 + 170, 268, 7, CM);
        var ladders = d.Txs.Where(x => x.Kind != 1).Take(3).ToList();
        for (int k = 0; k < 3; k++)
        {
            float x = x0 + 166 + k * 46;
            if (k >= ladders.Count && k > 0) continue;   // no empty ladders past the ship's radios and beacons
            pen.Rect(x, 282, 24, 174, new Color(10, 18, 40)); pen.Box(x, 282, x + 24, 456, 1, k < ladders.Count ? CM : CD);
            if (k >= ladders.Count) continue;
            var tx = ladders[k];
            float lvl = tx.Max > 0 ? MathHelper.Clamp(tx.Radius / tx.Max, 0, 1) : 0;
            for (int j = 0; j < 20; j++)
            {
                float y = 450 - j * 8.4f;
                bool on = j / 20f < lvl;
                pen.Line(x + 4, y, x + 20, y, on ? 2.2f : 1, on ? (tx.Broadcasting ? C : CM) : CD);
                if (j % 4 == 0 && k == 2) pen.Text((j * 5).ToString(), x + 28, y - 4, 5.5f, CM);
            }
            pen.Line(x - 3, 450 - lvl * 168, x + 27, 450 - lvl * 168, 1.5f, Wh);
            pen.Text(tx.Code + " " + Dist(tx.Radius).Replace(" ", ""), x + 12, 460, 6.5f, tx.Broadcasting ? C : CM, Align.Center);
        }
    }

    // ---- centre: terminal log and the pop-up

    private static void Terminal(Pen pen, Data d, float x0, float x1, float y0, float y1, double t)
    {
        Header(pen, x0, x1, y0, "TERM-01A0010", null);
        const float px = 9, lh = 13;
        int cols = (int)((x1 - x0 - 16) / (px * 0.65f));
        var lines = new List<Line>
        {
            new Line("PROTOGEN Ship Communications System v1.0", 1),
            new Line(Short(d.Ship, cols) , 0),
            new Line("", 0),
        };
        int radios = d.Txs.Count(x => x.Kind == 0), lasers = d.Txs.Count(x => x.Kind == 1), beacons = d.Txs.Count(x => x.Kind == 2);
        lines.Add(new Line("> Antennas: " + d.Txs.Count(x => x.Kind == 0 && x.Broadcasting) + "/" + radios + " broadcasting" + (d.Range > 0 ? ", range " + Dist(d.Range) : ""), radios == 0 ? 2 : 0));
        var link = d.Txs.FirstOrDefault(x => x.Kind == 1 && x.Laser == MyLaserAntennaStatus.Connected) ?? d.Txs.FirstOrDefault(x => x.Kind == 1);
        lines.Add(new Line("> Laser link: " + (link == null ? "none fitted" : LaserText[Math.Min(5, (int)link.Laser)].ToLowerInvariant() + (link.Link != null ? " - " + link.Link : "")), 0));
        lines.Add(new Line("> Beacons: " + (beacons == 0 ? "none fitted" : d.Txs.Count(x => x.Kind == 2 && x.Broadcasting) + "/" + beacons + " on"), beacons == 0 ? 2 : 0));
        lines.Add(new Line("> Signals: " + d.Sigs.Count + " (" + d.RelCount[0] + " friendly, " + d.RelCount[1] + " neutral, " + d.RelCount[2] + " hostile)", d.RelCount[2] > 0 ? 3 : 0));
        if (d.Docked != null) lines.Add(new Line("> Docked: " + d.Docked, 1));
        lines.Add(new Line("> System " + (d.Receiving > 0 || d.Broadcasting > 0 ? "READY" : "NO TRANSMITTERS ON"), d.Receiving > 0 || d.Broadcasting > 0 ? 1 : 2));
        lines.Add(new Line("", 0));
        bool pop = d.PopTitle != null && Now - d.PopAt < 10;
        float popH = 120, bottom = pop ? y1 - popH - 26 : y1 - 30;
        int room = (int)((bottom - (y0 + 20)) / lh);
        int events = Math.Max(0, room - lines.Count - 1);
        var v = Shown ?? new View();
        v.LogUp = Top(v.LogUp, d.Log.Count, events);
        Wheel(pen, x0, y0, x1, y1, up => v.LogUp = Math.Max(0, v.LogUp + 3 * up));
        int start = Math.Max(0, d.Log.Count - events - v.LogUp);
        for (int i = start; i < d.Log.Count - v.LogUp; i++) lines.Add(d.Log[i]);
        lines.Add(v.LogUp > 0 ? new Line("> " + v.LogUp + " newer below", 2) : new Line((int)(t * 2) % 2 == 0 ? "> _" : ">", 0));
        for (int i = 0; i < lines.Count && i < room + 1; i++)
        {
            var l = lines[i];
            if (string.IsNullOrEmpty(l.Text)) continue;
            var col = l.Col == 1 ? Wh : l.Col == 2 ? Amb : l.Col == 3 ? Bad : i < 2 ? CM : C;
            pen.Text(Short(l.Text, cols), x0 + 12, y0 + 20 + i * lh, px, col);
        }
        pen.Text("SYSTEM TERMINAL", x1 - 14, y1 - 16, 7, CM, Align.Right);
        pen.Line(x1 - 12, y1 - 12, x1 + 6, y1 - 12, 1, CD);

        if (!pop) return;
        float bx0 = x0 + 20, bx1 = x1 - 20, by0 = y1 - popH - 20, by1 = y1 - 24;
        bool blink = (int)((Now - d.PopAt) * 3) % 2 == 0 && Now - d.PopAt < 2;
        pen.Box(bx0 - 6, by0 - 6, bx1 + 6, by1 + 6, 2, d.PopBad ? Bad : Wh);
        pen.Rect(bx0, by0, bx1 - bx0, by1 - by0, blink ? Wh : PopBg);
        pen.Text(d.PopTitle, bx0 + 14, by0 + 8, 20, d.PopBad ? new Color(150, 30, 20) : PopInk, Align.Left, false);
        int pc = (int)((bx1 - bx0 - 28) / (10 * 0.65f));
        pen.Text(d.PopBad ? "SIGNAL TYPE" : "TRANSMISSION TYPE", bx0 + 16, by0 + 40, 10, PopMid, Align.Left, false);
        pen.Text(d.PopType ?? "", bx1 - 14, by0 + 40, 10, PopInk, Align.Right, false);
        pen.Text("FROM", bx0 + 16, by0 + 56, 10, PopMid, Align.Left, false);
        pen.Text(Short(d.PopFrom, pc - 8), bx1 - 14, by0 + 56, 10, PopInk, Align.Right, false);
        pen.Line(bx0 + 14, by0 + 72, bx1 - 14, by0 + 72, 1, new Color(150, 158, 170));
        string tx = d.PopText ?? "";
        int mc = (int)((bx1 - bx0 - 28) / (9 * 0.65f));
        for (int i = 0; i < 2 && tx.Length > 0; i++)
        {
            string part;
            if (tx.Length > mc && i == 0)
            {
                int cut = tx.LastIndexOf(' ', mc);
                part = tx.Substring(0, cut > mc / 2 ? cut : mc);
            }
            else part = Short(tx, mc);
            pen.Text(part, bx0 + 16, by0 + 78 + i * 13, 9, PopInk);
            tx = tx.Length > part.Length ? tx.Substring(part.Length).TrimStart() : "";
        }
    }

    // ---- right: the chat traffic and the signals in range

    private static void Table(Pen pen, float x0, float x1, float hy, (float X, string T, Align A)[] cols)
    {
        foreach (var (x, s, a) in cols) pen.Text(s + " v", x, hy, 6.5f, CM, a);
        pen.Line(x0, hy + 10, x1, hy + 10, 1, CD);
    }

    private static void Scroll(Pen pen, float x, float y, int rows, int top, int total)
    {
        float h = rows * 19;
        pen.Line(x, y, x, y + h, 3, CD);
        float bar = total <= rows ? h : Math.Max(10, h * rows / total), at = total <= rows ? 0 : (h - bar) * top / (total - rows);
        pen.Line(x, y + at, x, y + at + bar, 3, C);
    }

    /// <summary>The text size of the table rows: big enough to read on a small cockpit screen.</summary>
    private const float Row = 9f;

    private static void Traffic(Pen pen, Data d, float x0, float x1, float y, int rows)
    {
        Header(pen, x0, x1, y, "MSG-01A0032", "MESSAGE TRAFFIC");
        float w = x1 - x0, hy = y + 22;
        float cFrom = x0 + 4, cTime = x0 + w * 0.26f, cMsg = x0 + w * 0.40f, cCh = x1 - 10;
        Table(pen, x0, x1, hy, new[] { (cFrom, "FROM", Align.Left), (cTime, "TIME", Align.Left), (cMsg, "MESSAGE", Align.Left), (cCh, "CHANNEL", Align.Right) });
        int msgCols = (int)((cCh - 52 - cMsg) / (Row * 0.65f));
        int fromCols = (int)((cTime - cFrom - 6) / (Row * 0.65f));
        var v = Shown ?? new View();
        var chat = v.Channel < 0 ? d.Chat : d.Chat.Where(m => ChannelOf(m) == v.Channel).ToList();
        // scrolled back, the list stays put when messages come in
        if (v.ChatTop > 0) v.ChatTop += chat.Count(m => m.At > v.Newest);
        v.Newest = d.LastMsg;
        v.ChatTop = Top(v.ChatTop, chat.Count, rows);
        string[] names = { "GLOBAL", "FACTION", "PRIVATE" };
        if (chat.Count == 0) pen.Text(v.Channel < 0 ? "NO TRAFFIC" : "NO " + names[v.Channel] + " MESSAGES", (x0 + x1) / 2, hy + 40, 10, CD, Align.Center, false);
        for (int i = 0; i < rows && v.ChatTop + i < chat.Count; i++)
        {
            var m = chat[v.ChatTop + i];
            float ry = hy + 18 + i * 19;
            var col = m.Out ? C : m.Channel == "DOCK" && m.Level == 2 ? Amb : m.Channel == "DOCK" && m.Level == 1 ? Grn : Wh;
            pen.Text(Short((m.Out ? "> " : "") + m.From.ToUpperInvariant(), fromCols), cFrom, ry, Row, col);
            pen.Text(m.At.ToLocalTime().ToString("HH:mm", ReactorApp.C), cTime, ry, Row, C);
            pen.Text(Short(m.Text.Replace('\n', ' '), msgCols), cMsg, ry, Row, col);
            pen.Text(m.Channel, cCh, ry, Row, m.Channel == "FACTION" ? Grn : m.Channel == "PRIVATE" ? Amb : m.Channel == "DOCK" ? Btn : CM, Align.Right);
        }
        Scroll(pen, x1 - 4, hy + 16, rows, v.ChatTop, chat.Count);
        Wheel(pen, x0, y, x1, hy + 22 + rows * 19 + 32, up => v.ChatTop = Math.Max(0, v.ChatTop - 2 * up));
        float by = hy + 22 + rows * 19, cw = Math.Min(86, (w - 60) / 3 - 20);
        for (int i = 0; i < 3; i++)
        {
            float x = x0 + 12 + i * (cw + 30);
            int ch = i;
            // the picked one again: every message
            Pick(pen, x, by, cw, names[i], d.ChanCount[i], i, v.Channel, () => { v.Channel = v.Channel == ch ? -1 : ch; v.ChatTop = 0; });
            if (i < 2) pen.Line(x + cw + 4, by + 12, x + cw + 26, by + 12, 1, CM);
        }
    }

    private static void Signals(Pen pen, Data d, float x0, float x1, float y, int rows)
    {
        Header(pen, x0, x1, y, "SIG-01A0033", "SIGNALS IN RANGE");
        float w = x1 - x0, hy = y + 22;
        float cName = x0 + 4, cId = x0 + w * 0.40f, cDist = x0 + w * 0.72f, cRel = x1 - 10;
        Table(pen, x0, x1, hy, new[] { (cName, "SOURCE", Align.Left), (cId, "SIGNAL ID", Align.Left), (cDist, "RANGE", Align.Right), (cRel, "RELATION", Align.Right) });
        int nameCols = (int)((cId - cName - 6) / (Row * 0.65f));
        string[] rel = { "FRIENDLY", "NEUTRAL", "HOSTILE" };
        var v = Shown ?? new View();
        var sigs = v.Relation < 0 ? d.Sigs : d.Sigs.Where(s => s.Rel == v.Relation).ToList();
        v.SigTop = Top(v.SigTop, sigs.Count, rows);
        if (sigs.Count == 0) pen.Text(d.Receiving > 0 ? (v.Relation < 0 ? "NO SIGNALS" : "NO " + rel[v.Relation] + " SIGNALS") : "NO RECEIVING ANTENNA", (x0 + x1) / 2, hy + 40, 10, CD, Align.Center, false);
        for (int i = 0; i < rows && v.SigTop + i < sigs.Count; i++)
        {
            var s = sigs[v.SigTop + i];
            float ry = hy + 18 + i * 19;
            var col = s.Rel == 2 ? Bad : s.Rel == 0 ? Grn : C;
            pen.Text(Short(s.Name, nameCols), cName, ry, Row, Wh);
            pen.Text(s.Code + " " + s.Kind, cId, ry, Row, CM);
            pen.Text(Dist(s.Dist), cDist, ry, Row, C, Align.Right);
            pen.Text(rel[s.Rel], cRel, ry, Row, col, Align.Right);
        }
        int more = sigs.Count - rows - v.SigTop;
        if (more > 0) pen.Text("+" + more + " MORE", cDist, hy + 18 + rows * 19 - 2, 6.5f, CM, Align.Right);
        Scroll(pen, x1 - 4, hy + 16, rows, v.SigTop, sigs.Count);
        Wheel(pen, x0, y, x1, hy + 26 + rows * 19 + 32, up => v.SigTop = Math.Max(0, v.SigTop - 2 * up));
        float by = hy + 26 + rows * 19, cw = Math.Min(86, (w - 60) / 3 - 20);
        Color[] cc = { new Color(40, 120, 80), Btn, new Color(150, 60, 50) };
        for (int i = 0; i < 3; i++)
        {
            float x = x0 + 12 + i * (cw + 30);
            int r = i;
            Pick(pen, x, by, cw, rel[i], d.RelCount[i], i, v.Relation, () => { v.Relation = v.Relation == r ? -1 : r; v.SigTop = 0; }, cc[i]);
            if (i < 2) pen.Line(x + cw + 4, by + 12, x + cw + 26, by + 12, 1, CM);
        }
    }
}

/// <summary>
/// The Comms app's own record of incoming chat. A chat filter plugin (Chat Filter) hides a message by skipping the HUD's
/// chat handler, and that handler is also what puts it in the game's chat history, so the history never has it. This listens
/// to the same multiplayer events itself, keeps the messages the game would have kept (the same channel rules as
/// MyHudChat), and hands the history whichever of them it doesn't already have. Client-side only, and only messages this
/// PC already received. Off unless the player turns it on (Virtual Displays setting "Show filtered chat on screens"), so a
/// chat filter keeps working the way its user expects.
/// </summary>
internal static class ChatLog
{
    /// <summary>Set by Virtual Displays from its settings; stays false where nothing sets it.</summary>
    public static bool Enabled { get; set; }
    private const int Keep = 100;
    private static readonly List<MyUnifiedChatItem> log = new List<MyUnifiedChatItem>();
    private static Sandbox.Engine.Multiplayer.MyMultiplayerBase attached;

    /// <summary>Listens to the current game's chat (again after a world change; a new world starts an empty log).</summary>
    private static void Attach()
    {
        var mp = Sandbox.Engine.Multiplayer.MyMultiplayer.Static;
        if (mp == attached) return;
        try
        {
            if (attached != null) { attached.ChatMessageReceived -= OnChat; attached.ScriptedChatMessageReceived -= OnScripted; }
        }
        catch { }
        attached = mp;
        lock (log) log.Clear();
        if (mp == null) return;
        try { mp.ChatMessageReceived += OnChat; mp.ScriptedChatMessageReceived += OnScripted; }
        catch (Exception e) { attached = null; Plugin.Log.Throttled("comms: can't listen to chat: " + e.Message); }
    }

    /// <summary>Stops listening and forgets the log (when turned off, and when the session unloads).</summary>
    public static void Detach()
    {
        try
        {
            if (attached != null) { attached.ChatMessageReceived -= OnChat; attached.ScriptedChatMessageReceived -= OnScripted; }
        }
        catch { }
        attached = null;
        lock (log) log.Clear();
    }

    private static void Add(MyUnifiedChatItem item)
    {
        lock (log)
        {
            log.Add(item);
            if (log.Count > Keep) log.RemoveRange(0, log.Count - Keep);
        }
    }

    private static void OnChat(ulong steamUserId, string text, ChatChannel channel, long targetId, VRage.GameServices.ChatMessageCustomData? custom)
    {
        try
        {
            var s = MySession.Static;
            var me = s?.LocalHumanPlayer;
            if (me == null || string.IsNullOrEmpty(text)) return;
            long myId = s.LocalPlayerId;
            long sender = custom?.SenderId is ulong sid ? (long)sid : s.Players.TryGetIdentityId(steamUserId);
            string author = custom?.AuthorName;
            var now = DateTime.UtcNow;
            switch (channel)
            {
                case ChatChannel.Private:
                    if (targetId != myId && sender != myId) return;
                    Add(MyUnifiedChatItem.CreatePrivateMessage(text, now, sender, targetId));
                    return;
                case ChatChannel.Faction:
                    var theirs = s.Factions.TryGetPlayerFaction(sender);
                    var mine = s.Factions.TryGetPlayerFaction(me.Identity.IdentityId);
                    if (theirs == null || mine == null || theirs.FactionId != mine.FactionId) return;
                    Add(MyUnifiedChatItem.CreateFactionMessage(text, now, sender, targetId));
                    return;
                case ChatChannel.GlobalScripted:
                    Add(MyUnifiedChatItem.CreateScriptedMessage(text, now, string.IsNullOrEmpty(author) ? VRage.MyTexts.GetString(Sandbox.Game.Localization.MySpaceTexts.ChatBotName) : author));
                    return;
                case ChatChannel.BroadcastController:
                    if (Sandbox.MySandboxGame.Config.MuteBroadcastControllers || me.Identity.IdentityId != targetId) return;
                    Add(MyUnifiedChatItem.CreateScriptedMessage(VRage.MyTexts.SubstituteTexts(text), now, author));
                    return;
                case ChatChannel.ChatBot:
                    Add(MyUnifiedChatItem.CreateChatbotMessage(text, now, sender, targetId));
                    return;
                default:
                    Add(MyUnifiedChatItem.CreateGlobalMessage(text, now, sender));
                    return;
            }
        }
        catch (Exception e) { Plugin.Log.Throttled("comms: a chat message couldn't be kept: " + e.Message); }
    }

    private static void OnScripted(string message, string author, string font, Color color)
    {
        if (!string.IsNullOrEmpty(message)) Add(MyUnifiedChatItem.CreateScriptedMessage(message, DateTime.UtcNow, author));
    }

    /// <summary>
    /// Adds to the game's history the messages this log has and it doesn't: the same text from the same sender (or author)
    /// within 10 s of one already there counts as that one.
    /// </summary>
    public static void AddMissing(List<MyUnifiedChatItem> history)
    {
        if (!Enabled) { if (attached != null) Detach(); return; }
        Attach();
        lock (log)
        {
            if (log.Count == 0) return;
            var used = new bool[history.Count];
            int n = history.Count;
            foreach (var it in log)
            {
                bool found = false;
                for (int i = 0; i < n && !found; i++)
                {
                    var h = history[i];
                    if (used[i] || h == null || h.Text != it.Text) continue;
                    if (!string.IsNullOrEmpty(it.CustomAuthor) ? h.CustomAuthor != it.CustomAuthor : h.SenderId != it.SenderId) continue;
                    if (Math.Abs((h.Timestamp - it.Timestamp).TotalSeconds) > 10) continue;
                    used[i] = found = true;
                }
                if (!found) history.Add(it);
            }
        }
    }
}
