using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Kunio.Game.Content.Statistics;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Loop;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;

namespace Kunio.Client.Net;

/// <summary>
/// E5.m: the network game of this run, kept across the Join, Lobby and match scenes (no autoload: each scene ticks it): the
/// <see cref="NetClient"/> (protocol in Game.Net), the in-client host's <see cref="ServerThread"/> when this client hosts, and the
/// smoke run's extra clients and pilots. The match each client builds is the pack's <see cref="ClassicNetMatch"/>, wrapped in a
/// <see cref="TappedNetMatch"/> so the picture can follow the session.
/// </summary>
public static partial class NetSession
{
    public const int DefaultPort = 7777;

    private static readonly Stopwatch s_watch = Stopwatch.StartNew();

    public static long Now => s_watch.ElapsedMilliseconds;

    public static NetClient? Client { get; private set; }
    public static CareerArchive? Careers { get; private set; }
    private static ServerThread? s_directHost;
    private static MednafenRoom? s_room;
    public static ServerThread? Host => s_room?.Host ?? s_directHost;
    public static bool Mednafen => s_room != null;
    public static MednafenTransport? Relay => s_room?.Relay;
    public static bool Migrating => s_room?.Migrating == true;

    /// <summary>The tap of <see cref="Client"/>'s running match (the picture's source), null outside a match.</summary>
    public static TappedNetMatch? Tap { get; private set; }

    /// <summary>Log lines of the client and the host, newest last (the lobby shows the tail).</summary>
    public static readonly List<string> Log = new();
    public static readonly List<ReviewEntry> Reports = new();
    public static bool CurrentReport { get; private set; }

    /// <summary>Smoke (<c>--smoke-netplay</c>): more in-process clients, ticked with <see cref="Client"/>, and a pilot per client.</summary>
    public static readonly List<NetClient> Extra = new();
    public static readonly List<LobbyPilot> Pilots = new();
    public static double SmokeSeconds { get; set; }

    /// <summary>Confirmed-state hashes by client (the own client first) and the host's (smoke check).</summary>
    public static readonly List<Dictionary<int, ulong>> ClientHashes = new();
    public static readonly Dictionary<int, ulong> HostHashes = new();

    public static string GameplayHashText => KunioSession.Content?.GameplayHash ?? "";

    /// <summary>Starts the in-client host on <paramref name="port"/> (0: a free one) with the loaded pack.</summary>
    public static ServerThread StartHost(int port, string key, string roomName, bool debug = false)
    {
        StopHost();
        s_directHost = ServerThread.Start(port, clock => Options(clock, key, roomName, false, debug));
        s_directHost.Hashed += (step, h) => { lock (HostHashes) HostHashes[step] = h; };
        AddLog($"hosting on UDP {s_directHost.Port}");
        PrepareOwnUpdates(s_directHost);
        return s_directHost;
    }

    private static ServerOptions Options(Func<long> clock, string key, string roomName, bool relay, bool debug = false)
    {
        var prg = KunioSession.Prg ?? throw new InvalidOperationException("No game data loaded.");
        byte[] hash = Convert.FromHexString(GameplayHashText);
        var settings = new Kunio.Client.Settings.SettingsStore().Load();
        // The compatibility smoke starts a legacy room directly. The ordinary
        // 20/30 Hz smoke still drives the host's speed selector.
        if (SmokeSeconds > 0 && System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_MATCH_FPS") == "60")
            settings.SimulationFps = 60;
        var text = Kunio.Client.Settings.ClientText.For(settings);
        var registry = KunioSession.Content?.Teams;
        var teams = registry?.Entries;
        string? stats = SmokeSeconds == 0 ? ProjectSettings.GlobalizePath("user://referee") : null;
        if (relay)
        {
            string label = text.Format("net.med.room_name", roomName);
            if (System.Text.Encoding.UTF8.GetByteCount(label) <= 32) roomName = label;
        }
        if (stats != null) AddLog($"referee: {stats}");
        return new ServerOptions(RoomKey.FromText(key), Hello.CurrentGameVersion, hash, clock,
            (config, seed) => ClassicNetMatch.Create(prg, config, seed))
        {
            RoomName = roomName,
            CareerRom = prg,
            CareerPath = relay || debug || SmokeSeconds > 0 ? null : ProjectSettings.GlobalizePath("user://network-career.bin"),
            EarlierReports = stats != null ? (series, games) => ReviewEntry.EarlierReports(stats, series, games) : null,
            Referee = stats != null && registry != null ? (start, names, series) =>
                new Kunio.Game.Content.Statistics.MatchReferee(stats, registry, text, start.Config, start.ModTeams, names,
                    series, start.Series.Games + 1, start.Squad != null) : null,
            // E7.m: the registry's teams; a mod team's record from the registry (listen server).
            TeamLooks = KunioSession.Content?.Teams.Looks(),
            // E30.u: RoomInfo names a mod team as this host does (a classic one: by its number, in the reader's language).
            TeamName = n => teams != null && n >= 0 && n < teams.Count && !teams[n].IsClassic ? teams[n].Name(text) : null,
            Mods = relay ? null : OwnMods(),
            TeamMatchFactory = KunioSession.Content is { } content
                ? (config, seed, mod0, mod1) => ClassicNetMatch.Create(prg, config, seed, content.Teams.MatchRecords(config, prg, mod0, mod1))
                : null,
            // The host's settings initialize the room's shot, skill and speed rules.
            Config = new Kunio.Game.Core.Flow.MatchConfig(humans0: 0, humans1: 0, allowSameTeam: true, viewRule: (Kunio.Game.Core.ClassicViewRule)settings.Screen, shotRule: settings.ShotRule, skillRule: settings.SkillRule, goalReplays: settings.GoalReplays,
                replaySeconds: settings.ReplaySeconds, replaySlowdown: settings.ReplaySlowdown, simulationFps: settings.SimulationFps),
            KitTable = KunioSession.SpriteImage is { } image ? Kunio.Game.Net.Lobbies.KitTable.From(image) : Kunio.Game.Net.Lobbies.KitTable.ByIndex,   // E20.k: T358's kit table
            UpdateRate = ServerOptions.ListenUpdateRate,                        // E30.q: the packages come later (PrepareOwnUpdates)
        };
    }

    /// <summary>E30.h: the platform sent in Hello (the server offers its server package for it).</summary>
    public static string? Platform =>
        System.Runtime.InteropServices.RuntimeInformation.OSArchitecture != System.Runtime.InteropServices.Architecture.X64 ? null
        : OperatingSystem.IsWindows() ? "windows-x64" : OperatingSystem.IsLinux() ? "linux-x64" : null;

    /// <summary>E30.h: the release install this game runs from (<c>&lt;root&gt;/game/</c> or <c>versions/&lt;v&gt;/game/</c> with its
    /// manifest.json); null in the Godot editor or a development build.</summary>
    public static Kunio.Game.Update.InstallLayout? OwnLayout
    {
        get
        {
            if (!s_layoutRead)
            {
                s_layoutRead = true;
                s_layout = Kunio.Game.Update.InstallLayout.FromGameFolder(System.IO.Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".");
            }
            return s_layout;
        }
    }

    private static bool s_layoutRead;
    private static Kunio.Game.Update.InstallLayout? s_layout;

    /// <summary>E30.h: the server's offer to <see cref="Client"/> and its download (null: none came).</summary>
    public static UpdateFlow? Update { get; private set; }

    /// <summary>E30.j (docs/UPDATES.md §5): the room as the server last described it to <see cref="Client"/> as an info spectator
    /// (floor-only: another protocol or simulation); null: none came.</summary>
    public static RoomInfoRecord? RoomInfo { get; private set; }

    // E30.h, E30.q (docs/UPDATES.md §4): a listen server offers the client and the editor it runs from. Their files are checked and
    // deflated on a background thread when this client hosts (a release client is ≈ 190 MB: seconds of work; a player who only joins
    // never pays it), into a cache folder of this host; the host offers them when ready, also to the peers already waiting. The store
    // goes with the host (StopHost), or with the process.
    private static System.Threading.Tasks.Task<Kunio.Game.Net.Update.UpdateStore?>? s_ownStore;
    private static int s_ownStores;
    private static bool s_exitHooked;

    private static void PrepareOwnUpdates(ServerThread host)
    {
        if (OwnLayout is null) return;                                         // the Godot editor or a development build
        string dir = System.IO.Path.GetDirectoryName(OS.GetExecutablePath())!;
        string cache = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"kunio-update-{System.Environment.ProcessId}-{++s_ownStores}");
        var lines = new List<string>();
        var task = System.Threading.Tasks.Task.Run(() => OwnInstall.Store(dir, cache, lines));
        s_ownStore = task;
        task.ContinueWith(t =>                                                  // on a pool thread: the host takes it on its own thread
        {
            if (t.IsFaulted) host.Note("update: the own install cannot be offered: " + t.Exception?.GetBaseException().Message);
            else if (t.Result is { } store) host.SetUpdates(store, lines);
            else foreach (string line in lines) host.Note(line);
        }, System.Threading.Tasks.TaskScheduler.Default);
        if (s_exitHooked) return;
        s_exitHooked = true;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>                       // the cache folder goes with the process
        {
            if (s_ownStore is { IsCompletedSuccessfully: true } t) t.Result?.Dispose();
        };
    }

    // E30.q: after the host's thread stopped (nothing reads the store any more); a deflate still running is disposed when done.
    private static void DisposeOwnUpdates()
    {
        if (s_ownStore is not { } task) return;
        s_ownStore = null;
        task.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result?.Dispose(); }, System.Threading.Tasks.TaskScheduler.Default);
    }

    // E7.w: the mods of the host's content (the mods folder's, in load order), offered to its clients.
    private static Kunio.Game.Net.Mods.ModOfferSet? OwnMods()
    {
        if (KunioSession.Content is not { } content) return null;
        var folders = Kunio.Game.Content.Packs.ModSet.Folders(RomPicker.ModsFolder(), null);
        var mods = Kunio.Game.Content.Packs.ModShare.ForContent(folders, content.PackList);
        try { return mods.Count == 0 ? null : new Kunio.Game.Net.Mods.ModOfferSet(mods); }
        catch (ArgumentException e) { AddLog("mods: not offered: " + e.Message); return null; }
    }

    /// <summary>A lost connection can be retried. Only a numbered player in Match or Result
    /// has a server reservation. Everyone else rejoins the existing room normally.</summary>
    public static (string Address, int Port, string Key, string Name, byte[]? Token, HelloRole Role, bool Mednafen, string Password, bool Ticket)? LastRoom { get; private set; }
    internal static long? ReturnDeniedAt { get; private set; }

    /// <summary>Connects <see cref="Client"/> to <paramref name="address"/>:<paramref name="port"/>; with <paramref name="token"/> it asks for
    /// its kept slot back (§10). E30.d: <paramref name="role"/> is the join screen's Играть / Смотреть (the Hello role wish).</summary>
    public static NetClient Join(string address, int port, string key, string name, byte[]? token = null, HelloRole role = HelloRole.Play,
        bool mednafen = false, string password = "", bool resume = false, bool ticket = false, string? publicAddress = null, bool invited = false)
    {
        Leave(stopHost: mednafen);
        if (mednafen) s_room = new MednafenRoom(address, port, key, password, !invited && !resume && token == null && role == HelloRole.Play,
            clock => Options(clock, key, name, true));
        NetClient client = Connect(address, port, key, name, token, role, connection: s_room, ticket: ticket);
        ShareAddress = publicAddress ?? address;
        SharePort = port;
        ShareKey = key;
        ShareTicket = ticket;
        Client = client;
        Careers = SmokeSeconds > 0 || DebugRoom != null ? null :
            new CareerArchive(KunioSession.Prg!, ProjectSettings.GlobalizePath("user://network-careers"));
        if (!resume && token == null) LastRoom = null;
        JoinedAddress = $"{address}:{port}";
        bool reclaiming = token != null;
        void RememberRoom()
        {
            if (Migrating || Host != null) { LastRoom = null; return; }
            if (client.Lobby == null || client.ReconnectToken.Length == 0) return;
            bool seated = client.HumanNumber > 0 && client.Lobby.Phase is LobbyPhase.Match or LobbyPhase.Result;
            // A spectator snapshot can arrive before the server answers Reconnect.
            if (reclaiming && !seated) return;
            if (seated) { reclaiming = false; ReturnDeniedAt = null; }
            LastRoom = (address, port, key, name, seated ? client.ReconnectToken : null, client.WishedRole, mednafen, password, ticket);
        }
        client.Other += message =>
        {
            if (!reclaiming || message is not Reject { Reason: CloseReason.NotAllowed }) return;
            reclaiming = false;
            ReturnDeniedAt = Now;
            LastRoom = null;
            RememberRoom();
        };
        client.LobbyChanged += () =>
        {
            if (client.HumanNumber > 0 && client.Lobby?.Career is { } career)
                Careers?.Store(career.Checkpoint.Span);
            RememberRoom();
        };
        return client;
    }

    /// <summary>E30.h: the address:port of the room joined last (for the updater's <c>--join</c>, E30.i).</summary>
    internal static string ShareAddress { get; set; } = "";
    internal static int SharePort { get; private set; }
    internal static string ShareKey { get; private set; } = "";
    internal static bool ShareTicket { get; private set; }
    public static string? JoinedAddress { get; private set; }

    /// <summary>Another client of this process (smoke only).</summary>
    public static NetClient JoinExtra(string address, int port, string key, string name, HelloRole role = HelloRole.Play)
    {
        NetClient c = Connect(address, port, key, name, role: role);
        Extra.Add(c);
        return c;
    }

    /// <summary>A client of this process. E31.e: <paramref name="wrap"/> wraps its UDP transport (a debug bot's
    /// <see cref="LagTransport"/>); <paramref name="tapped"/> false gives it the bare <see cref="ClassicNetMatch"/> (a bot is never drawn:
    /// no tap recording every step, and <see cref="PadBot"/> reads the match).</summary>
    private static NetClient Connect(string address, int port, string key, string name, byte[]? token = null, HelloRole role = HelloRole.Play,
        Func<ITransport, ITransport>? wrap = null, bool tapped = true, ITransport? connection = null, bool ticket = false)
    {
        var prg = KunioSession.Prg ?? throw new InvalidOperationException("No game data loaded.");
        byte[] hash = Convert.FromHexString(GameplayHashText);
        var hashes = new Dictionary<int, ulong>();
        ClientHashes.Add(hashes);
        NetClient? client = null;
        RoomKey authentication = ticket ? RoomKey.ForInvitation(key) : RoomKey.FromText(key);
        ITransport transport = connection ?? LiteNetTransport.Connect(address, port, authentication);
        if (wrap != null) transport = wrap(transport);
        // E42.c.2: distinguish a quiet transport from a stuck confirmed edge. No payloads or credentials.
        long lastReceive = -1, started = -1, lastConfirmed = -1;
        int confirmed = -1;
        if (tapped) transport.Received += (_, _, _) => lastReceive = Now;
        client = new NetClient(transport, authentication, Hello.CurrentGameVersion, name, hash,
            KunioSession.Content?.PackList ?? "", () => Now, start =>
            {
                var match = ClassicNetMatch.Create(prg, start.Config, start.Seed,      // E7.m: the Start's mod teams
                    KunioSession.Content?.Teams.MatchRecords(start.Config, prg, start.ModTeams[0], start.ModTeams[1]));
                match.ConfigureCareer(prg, start.Seed, start.Squad);
                if (!tapped) return match;
                var tap = new TappedNetMatch(match);
                if (ReferenceEquals(client, Client)) Tap = tap;
                return tap;
            }, token, role, Platform);
        var reports = new ReportReceiver();
        client.MatchStarted += _ =>
        {
            if (!ReferenceEquals(client, Client)) return;
            CurrentReport = false;
            if (client.LastStart?.Series.Games == 0) Reports.Clear();
        };
        client.Log += line => AddLog($"{name}: {line}");
        client.Other += m =>                                                    // E7.w: the server's mods
        {
            if (Mednafen && m is ModList or ModChunk or PackageChunk) return;
            if (Mednafen && m is UpdateOffer { Packages.Count: > 0 }) return;
            if (m is ModList list) BeginDownload(client, list);
            else if (m is ReportChunk report && ReferenceEquals(client, Client) && reports.Receive(report) is { } bytes
                && MatchReview.Decode(bytes) is { } review)
            {
                if (Reports.Count > 0 && Reports[0].Report.SeriesId != review.Report.SeriesId) Reports.Clear();
                if (Reports.All(e => e.Report.MatchId != review.Report.MatchId))
                {
                    Reports.Add(new ReviewEntry(review));
                    Reports.Sort((a, b) => b.Report.Game.CompareTo(a.Report.Game));
                }
                CurrentReport = true;
            }
            else if (m is ModChunk chunk && ReferenceEquals(client, s_downloadClient)) OnChunk(client, chunk);
            else if (m is UpdateOffer offer && ReferenceEquals(client, Client))   // E30.h: the server's version
            {
                Update?.Dispose();
                Update = new UpdateFlow(client, offer, OwnLayout);
                AddLog($"update: the server offers {offer.GameVersion} (protocol {offer.Protocol}, simulation {offer.SimulationVersion}): "
                    + (offer.Packages.Count == 0 ? "no packages" : string.Join(", ", offer.Packages.Select(p => $"{p.Name} {p.Version}"))));
            }
            else if (m is PackageChunk part && ReferenceEquals(client, Client)) Update?.OnChunk(part);
            else if (m is RoomInfo info && ReferenceEquals(client, Client))   // E30.j: the info spectator's view of the room
            {
                try { RoomInfo = RoomInfoRecord.Read(info); }
                catch (FormatException e) { AddLog("room info: malformed: " + e.Message); }
            }
        };
        client.MatchStarted += m =>
        {
            started = Now;
            confirmed = -1;
            lastConfirmed = -1;
            m.Session.StepConfirmed += (step, h) =>
            {
                if ((step + 1) % ServerCore.HashInterval == 0) hashes[step] = h;
                if (!ReferenceEquals(client, Client)) return;
                lastConfirmed = Now;
                if (confirmed < 0) GD.Print($"NET first confirmation step={step} after_ms={lastConfirmed - started}");
                confirmed = step;
            };
        };
        client.MatchEnded += () =>
        {
            if (!ReferenceEquals(client, Client)) return;
            long now = Now;
            long Age(long time) => time < 0 ? -1 : now - time;
            GD.Print($"NET match end stage={client.Stage} elapsed_ms={Age(started)} packet_age_ms={Age(lastReceive)}"
                + $" confirmed={confirmed} confirmation_age_ms={Age(lastConfirmed)}");
            Tap = null;
        };
        return client;
    }

    /// <summary>Ticks every client of this process with <paramref name="pad"/> for the own one (extras: the pilots' none), drains the
    /// host's log and steps the pilots.</summary>
    public static void Tick(byte pad, Func<int, byte>? sample = null) => Tick(pad, sample, null);

    internal static void Tick(byte pad, Func<int, byte>? sample, CallbackProfile? timing)
    {
        if (sample == null) Client?.Tick(pad);
        else Client?.Tick(sample);
        timing?.Mark(CallbackProfile.Phase.Client);
        for (int i = 0; i < Extra.Count; i++) Extra[i].Tick(SmokePad(i + 1));
        timing?.Mark(CallbackProfile.Phase.Extras);
        TickBots();
        for (int i = 0; i < Pilots.Count; i++)
            if (i != 0 || !NetSmoke.HoldsOwnPilot) Pilots[i].Step();          // E20.n: the host's pilot acts in the Room only
        while (Host != null && Host.TryTakeLog(out string line)) AddLog("host: " + line);
        timing?.Mark(CallbackProfile.Phase.Bots);
    }

    /// <summary>A changing pad for the smoke's clients (directions and A/B, never Start or Select).</summary>
    public static byte SmokePad(int client)
    {
        long t = Now / 400 + client * 7;
        ReadOnlySpan<byte> pads = [0x01, 0x02, 0x08, 0x04, 0x81, 0x42, 0x00, 0x09];
        return pads[(int)(t % pads.Length)];
    }

    public static void AddLog(string line)
    {
        GD.Print("NET " + line);
        Log.Add(line);
        if (Log.Count > 200) Log.RemoveRange(0, Log.Count - 200);
    }

    /// <summary>Quits the room (the slot is freed) and, if this client hosts, stops the host.</summary>
    public static void Leave(bool stopHost = true)
    {
        RoomChatOverlay.Remove();
        Kunio.Client.Video.HighlightSession.Room.Clear();
        ReturnDeniedAt = null;
        Reports.Clear();
        CurrentReport = false;
        if (Client is { Stage: not NetClientStage.Closed }) LastRoom = null;     // quitting frees the slot: nothing to reconnect to
        Client?.Quit();
        Client?.Dispose();
        Client = null;
        ShareKey = ShareAddress = "";
        ShareTicket = false;
        s_room = null;
        Tap = null;
        foreach (NetClient c in Extra) { c.Quit(); c.Dispose(); }
        Extra.Clear();
        Pilots.Clear();
        LeaveDebug();                                                           // E31.e: the debug room's bots
        if (stopHost) StopHost();
        Download = null;
        s_downloadClient = null;
        Update?.Dispose();                                                      // E30.h: the parts stay for a resume
        Update = null;
        RoomInfo = null;                                                        // E30.j
        if (s_ownContent != null)                                               // E7.w: back to the player's own mods
        {
            KunioSession.UsePack(s_ownContent);
            s_ownContent = null;
        }
    }

    /// <summary>E7.w: the download of the room's mods (null: none running or needed).</summary>
    public static Kunio.Game.Net.Mods.ModDownload? Download { get; private set; }

    /// <summary>E7.w: the cache of downloaded mods (one folder per mod version).</summary>
    public static string ModCache => System.IO.Path.Combine(OS.GetUserDataDir(), "net-mods");

    private static NetClient? s_downloadClient;
    private static Kunio.Game.Content.Packs.ResolvedContent? s_ownContent;

    // A client whose mods (ids and versions, in order) are not the server's downloads them into the cache, then loads the base pack with
    // exactly those mods and sends its new gameplay hash.
    private static void BeginDownload(NetClient client, ModList list)
    {
        if (Client != null && !ReferenceEquals(client, Client)) return;        // the smoke's extra clients share this content
        string own = string.Join(",", (KunioSession.Content?.PackList ?? "").Split(',').Skip(1).Select(p => p.Trim()));
        string room = string.Join(",", list.Mods.Select(m => $"{m.Id}@{m.Version}"));
        if (own == room) return;
        if (RomPicker.PackPath is null) { AddLog("mods: no base pack folder to load the room's mods with"); return; }
        s_downloadClient = client;
        Download = new Kunio.Game.Net.Mods.ModDownload(list, ModCache, client.Send);
        AddLog($"mods: the room has {room}; downloading what is missing ({Download.Total} bytes in all)");
        Download.Start();
        Finish(client);
    }

    private static void OnChunk(NetClient client, ModChunk chunk)
    {
        if (Download == null) return;
        Download.OnChunk(chunk);
        Finish(client);
    }

    private static void Finish(NetClient client)
    {
        if (Download is not { } d) return;
        if (d.Error != null) { AddLog("mods: download failed: " + d.Error); Download = null; return; }
        if (!d.Done) return;
        Download = null;
        try
        {
            var content = Kunio.Game.Content.Packs.ContentPack.LoadSet(RomPicker.PackPath!, d.Folders.ToArray());
            s_ownContent ??= KunioSession.Content;
            KunioSession.UsePack(content);
            client.UpdateGameplay(Convert.FromHexString(content.GameplayHash), content.PackList);
            AddLog($"mods: loaded {content.PackList} ({d.Received} bytes downloaded), gameplay {content.GameplayHash.Substring(0, 12)}");
        }
        catch (Exception e) when (e is Kunio.Game.Content.Packs.PackValidationException or System.IO.IOException or InvalidOperationException)
        {
            AddLog("mods: the room's mods do not load: " + e.Message);
        }
    }

    private static void StopHost()
    {
        s_directHost?.Dispose();
        s_directHost = null;
        DisposeOwnUpdates();
    }

    /// <summary>The side (0: odd numbers, 1: even) of a human number.</summary>
    public static int SideOf(int number) => (number - 1) % 2;
}
