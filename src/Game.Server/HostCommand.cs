using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using Kunio.Game.Content.Packs;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Game.Server.Admin;

namespace Kunio.Game.Server;

/// <summary>
/// E5.l: <c>host</c>, the dedicated server (NETPLAY.md §11). Loads the room key, the allowlist and the content pack, listens on UDP
/// with <see cref="LiteNetTransport"/> and runs one <see cref="ServerCore"/> room until SIGTERM/SIGINT (Ctrl+C). When the room closes
/// (everybody gone, E5.q) a fresh room opens on the same port. The allowlist is reloaded on SIGHUP (Linux) and when its file changes;
/// a list that does not parse keeps the previous one. The room key is never logged.
/// </summary>
public static class HostCommand
{
    /// <summary>The loop's sleep between ticks; the step is 50 ms and the grace 3 frames, so 1 ms keeps the deadline exact.</summary>
    private const int TickMs = 1;

    public static int Execute(string[] args, TextWriter output, TextWriter error) => Execute(args, output, error, default);

    internal static int Execute(string[] args, TextWriter output, TextWriter error, CancellationToken stop)
    {
        if (!HostOptions.TryParse(args, out HostOptions options, out string message))
        {
            error.WriteLine($"host: {message}");
            error.WriteLine("Run 'Kunio.Game.Server host --help' for the options.");
            return 2;
        }
        if (options.Help) { output.WriteLine(HostOptions.Usage); return 0; }

        using var log = new ServerLog(output, options.LogFile, error);
        return Run(options, log, stop);
    }

    private static int Run(HostOptions options, ServerLog log, CancellationToken stop)
    {
        if (!ReadSecret(options.KeyFile, "room key", out string secret, out string why)) { log.Write($"cannot start: {why}"); return 1; }
        RoomKey key = RoomKey.FromText(secret);
        string password = "";
        if (options.MednafenPasswordFile is string file && !ReadSecret(file, "Mednafen password", out password, out why))
        { log.Write($"cannot start: {why}"); return 1; }

        Allowlist? allow = null;
        if (options.AllowFile != null)
        {
            if (!Allowlist.TryLoad(options.AllowFile, out allow, out why)) { log.Write($"cannot start: allowlist {why}"); return 1; }
            log.Write($"allowlist {options.AllowFile}: {allow!.Count} entries");
        }
        else if (options.Mednafen == null) log.Write("no allowlist: every address may try the room key");
        else log.Write("Mednafen relay: IP filters are unavailable, name bans apply");

        string denyPath = options.AdminFile(LiveConfig.DenyFile);                       // E29.f: bans
        if (!Banlist.TryLoad(denyPath, out Banlist? bans, out why)) { log.Write($"cannot start: bans {why}"); return 1; }
        bans = bans!.Active(DateTime.UtcNow);
        if (bans.Bans.Count > 0) log.Write($"bans {denyPath}: {bans.Bans.Count} entries");
        if (options.Mednafen != null && bans.Bans.Any(b => b.Ip))
        { log.Write("cannot start: Mednafen cannot enforce active IP bans"); return 1; }
        var live = new LiveConfig(options, key, allow, bans, log.Write);

        ResolvedContent content;
        try
        {
            content = ContentPack.LoadSet(options.Pack, options.Mods.Select(options.ModPath).ToArray());
        }
        catch (Exception e) when (e is PackValidationException or IOException or UnauthorizedAccessException)
        {
            log.Write($"cannot start: content pack {options.Pack}: {e.Message}");
            return 1;
        }
        foreach (PackWarning w in content.Warnings) log.Write($"pack warning: {w.Code}: {w.Message}");
        log.Write($"content: {content.PackList}, gameplay hash {content.GameplayHash[..16]}...");
        var kitTable = ServerKits.Table(content);                                       // E20.k
        log.Write(kitTable == null ? "kits: no T358 sprite image in the packs: checking matching shirt indices"
            : "kits: T358 kit table on (a computer side never clashes, two captains' clash refuses the start)");

        string adminToken = "";
        if (options.AdminPort != null && !AdminToken.TryLoad(options.AdminTokenFile, log.Write, out adminToken, out why))
        { log.Write($"cannot start: {why}"); return 1; }

        DateTime startedAt = DateTime.UtcNow;
        Stopwatch watch = Stopwatch.StartNew();
        long Clock() => watch.ElapsedMilliseconds;
        byte[] gameplayHash = Convert.FromHexString(content.GameplayHash);
        // E30.g: the packages of --update, deflated once for every room of this run (disposed when the server stops).
        using Kunio.Game.Net.Update.UpdateStore? updates = options.UpdateDir == null ? null : UpdateRelease.Load(options.UpdateDir, log.Write);
        if (options.UpdateDir != null && updates != null) log.Write($"update: offered at {options.UpdateRate / 1e6:0.##} MB/s");

        ITransport transport;
        var refusedAt = new Dictionary<IPAddress, long>();                              // log a refused address once a minute
        try
        {
            transport = options.Mednafen is string address
                ? MednafenTransport.Dedicated(address, options.Port, secret, password)
                : LiteNetTransport.Listen(options.Port, () => live.Key, endpoint =>
            {
                string? refused = live.Refuses(endpoint.Address);                       // the allowlist, then the IP bans
                if (refused == null) return true;
                long now = Clock();
                if (!refusedAt.TryGetValue(endpoint.Address, out long at) || now - at >= 60_000)
                {
                    if (refusedAt.Count > 4096) refusedAt.Clear();
                    refusedAt[endpoint.Address] = now;
                    log.Write($"refused {endpoint.Address}: {refused}");
                }
                return false;
            });
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or System.Net.Sockets.SocketException)
        {
            log.Write($"cannot start: {e.Message}");
            return 1;
        }

        using (transport)
        using (var signals = new HostSignals(options.AllowFile, denyPath))
        {
            var connected = new HashSet<int>();
            transport.Connected += peer => connected.Add(peer);
            transport.Disconnected += (peer, _) => connected.Remove(peer);
            var relay = transport as MednafenTransport;
            string endpoint = transport is LiteNetTransport udp ? $"listening on UDP {udp.LocalPort}"
                : $"connecting to Mednafen {options.Mednafen}:{options.Port}";
            log.Write($"{endpoint}, game {Hello.CurrentGameVersion}, protocol {Hello.CurrentProtocol}, " +
                      $"at most {options.MaxPlayers} players, {options.MaxSpectators} spectators");

            uint roomId = 1;
            ServerCore core = OpenRoom(roomId);
            long closedAt = -1;
            AdminHost? admin = null;
            if (options.AdminPort is int adminPort)
            {
                if (AdminHost.Exposed(options.AdminBind))
                    log.Write($"warning: the admin API listens on {options.AdminBind}; publish it to loopback only");
                var info = new AdminServerInfo
                {
                    Version = Hello.CurrentGameVersion, Protocol = Hello.CurrentProtocol, StartedAt = startedAt, Port = options.Port,
                    Content = content.PackList, GameplayHash = content.GameplayHash, Allowlist = () => live.Allow?.Count,
                    Bans = () => live.Bans.Bans.Count,
                };
                try
                {
                    admin = new AdminHost(options.AdminBind, adminPort, adminToken, info, log.Ring, live, log.Write);
                    admin.StartAsync().GetAwaiter().GetResult();
                }
                catch (Exception e) when (e is IOException or InvalidOperationException or System.Net.Sockets.SocketException)
                {
                    log.Write($"cannot start: the admin API on {options.AdminBind}:{adminPort}: {e.Message}");
                    core.Dispose();
                    return 1;
                }

                admin.Publish(core.AdminSnapshot());
                log.Write($"admin API on http://{(options.AdminBind == HostOptions.DefaultAdminBind ? "127.0.0.1" : options.AdminBind)}:{admin.Port}/ " +
                          $"(token in {Path.GetFullPath(options.AdminTokenFile)})");
            }

            long publishedAt = Clock();
            bool announced = false;
            string? stopReason = null;
            using (WindowsTimer.Fine())
            {
                while (!signals.Stop && !stop.IsCancellationRequested)
                {
                    core.Tick();
                    if (relay?.Failure is string failure)
                    {
                        log.Write($"Mednafen connection failed ({failure})");
                        core.Dispose();
                        return 1;
                    }
                    if (relay != null && relay.Ready && !announced)
                    {
                        announced = true;
                        log.Write("Mednafen room ready");
                    }
                    if (admin != null && (admin.Queue.Drain(core) > 0 || Clock() - publishedAt >= AdminHost.SnapshotMs))
                    {
                        admin.Publish(core.AdminSnapshot());                            // E29.e: built here, read by the HTTP threads
                        publishedAt = Clock();
                    }

                    if (admin != null)
                    {
                        CountdownEnd end = admin.Countdown.Tick(core);                 // E29.i
                        if (end == CountdownEnd.Stop) { stopReason = "admin shutdown"; break; }
                        if (end == CountdownEnd.Restart) { log.Write("admin restart: closing the room"); core.Shutdown(); }
                    }

                    if (signals.TakeReload()) Reload();
                    live.Sweep(DateTime.UtcNow);
                    if (core.Closed)
                    {
                        if (closedAt < 0) closedAt = Clock();
                        else if (Clock() - closedAt > ServerHandshake.LingerMs + 500)
                        {
                            core.Dispose();
                            foreach (int peer in connected.ToArray()) transport.Disconnect(peer);    // peers still in the handshake
                            core = OpenRoom(++roomId);
                            closedAt = -1;
                            admin?.Publish(core.AdminSnapshot());                       // the admin host stays, the room id changes
                        }
                    }
                    Thread.Sleep(TickMs);
                }

                log.Write($"stopping ({stopReason ?? signals.Reason})");
                core.Shutdown();
                long until = Clock() + ServerHandshake.LingerMs + 200;
                while (Clock() < until && connected.Count > 0) { core.Tick(); Thread.Sleep(TickMs); }
                core.Dispose();
            }

            if (admin != null) admin.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        log.Write("stopped");
        return 0;

        // E7.w: the mods of the content (the --mods folders, in load order), offered to the clients; null without mods.
        Kunio.Game.Net.Mods.ModOfferSet? ServerMods()
        {
            var mods = ModShare.ForContent(options.Mods.Select(options.ModPath), content.PackList);
            try { return mods.Count == 0 ? null : new Kunio.Game.Net.Mods.ModOfferSet(mods); }
            catch (ArgumentException e) { log.Write($"mods are not offered: {e.Message}"); return null; }
        }

        ServerCore OpenRoom(uint id)
        {
            var serverOptions = new ServerOptions(live.Key, Hello.CurrentGameVersion, gameplayHash, Clock,
                (config, seed) => ClassicNetMatch.Create(content.Rom, config, seed))
            {
                RoomId = id,
                CareerRom = content.Rom,
                CareerPath = options.AdminFile("network-career.bin"),
                EarlierReports = options.RefereeDir is { } archive
                    ? (series, games) => Kunio.Game.Content.Statistics.ReviewEntry.EarlierReports(archive, series, games) : null,
                Referee = options.RefereeDir is { } stats ? (start, names, series) => new Kunio.Game.Content.Statistics.MatchReferee(
                    stats, content.Teams, Kunio.Game.Content.Text.Strings.Create("ru", content.Text), start.Config, start.ModTeams, names,
                    series, start.Series.Games + 1, start.Squad != null) : null,
                RoomName = live.RoomName,                                           // E29.f: admin-state.json over server.conf
                MaxPlayers = live.MaxPlayers,
                MaxSpectators = options.MaxSpectators,                              // E30.c
                KitTable = kitTable ?? Kunio.Game.Net.Lobbies.KitTable.ByIndex,
                // E7.m: the registry's teams (classic, then the mods' teams); a mod team's record comes from the registry.
                TeamLooks = content.Teams.Looks(),
                Mods = options.Mednafen == null ? ServerMods() : null,
                Updates = updates,                                                  // E30.g: --update
                UpdateRate = options.UpdateRate,
                TeamMatchFactory = (config, seed, mod0, mod1) =>
                    ClassicNetMatch.Create(content.Rom, config, seed, content.Teams.MatchRecords(config, content.Rom, mod0, mod1)),
                Config = new Kunio.Game.Core.Flow.MatchConfig(humans0: 0, humans1: 0, allowSameTeam: true, shotRule: live.Shots, skillRule: live.Skills, simulationFps: live.SimulationFps),   // E23, E32.f: the room's rules
            };
            var core = new ServerCore(transport, serverOptions);
            live.Prepare(core);                                                     // name bans, the lock
            core.Log += line => log.Write($"room {id}: {line}");
            core.MatchStarted += (seed, hash) => log.Write($"room {id}: match started, seed {seed}, start hash {hash:X16}");
            core.RoomClosed += () => log.Write($"room {id}: closed; a new room opens");
            log.Write($"room {id} '{live.RoomName}' open" + (live.Locked ? " (locked)" : ""));
            return core;
        }

        void Reload()
        {
            live.ReloadBans();
            if (options.AllowFile == null) return;
            if (Allowlist.TryLoad(options.AllowFile, out Allowlist? fresh, out string error))
            {
                live.Allow = fresh;
                log.Write($"allowlist reloaded: {fresh!.Count} entries");
            }
            else log.Write($"allowlist not reloaded, the previous one stays: {error}");
        }
    }

    /// <summary>The key is the key file's first line without the line end and surrounding spaces (any text, NETPLAY.md §4).</summary>
    private static bool ReadSecret(string path, string kind, out string secret, out string error)
    {
        secret = "";
        string text;
        try { text = File.ReadAllText(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error = $"cannot read the {kind} file {path}: {e.Message}";
            return false;
        }

        secret = text.Split('\n')[0].Trim();
        if (secret.Length == 0) { error = $"the {kind} file {path} is empty"; return false; }
        error = "";
        return true;
    }

    /// <summary>SIGTERM/SIGINT/SIGQUIT stop; SIGHUP (not on Windows, where it means the console closed) and a change of the
    /// allowlist file ask for a reload, taken by the loop after the file has been quiet for 200 ms.</summary>
    private sealed class HostSignals : IDisposable
    {
        private readonly List<PosixSignalRegistration> _registrations = new();
        private readonly List<FileSystemWatcher> _watchers = new();
        private volatile bool _stop;
        private long _reloadAt = -1;

        public HostSignals(params string?[] files)
        {
            _registrations.Add(PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stopping));
            _registrations.Add(PosixSignalRegistration.Create(PosixSignal.SIGINT, Stopping));
            _registrations.Add(PosixSignalRegistration.Create(PosixSignal.SIGQUIT, Stopping));
            if (!OperatingSystem.IsWindows())
                _registrations.Add(PosixSignalRegistration.Create(PosixSignal.SIGHUP, c => { c.Cancel = true; Request(); }));
            foreach (string? file in files)                                            // the allowlist and deny.txt (E29.f)
            {
                if (file == null) continue;
                string full = Path.GetFullPath(file);
                var watcher = new FileSystemWatcher(Path.GetDirectoryName(full)!, Path.GetFileName(full))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.CreationTime,
                };
                watcher.Changed += (_, _) => Request();
                watcher.Created += (_, _) => Request();
                watcher.Renamed += (_, _) => Request();
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
        }

        public bool Stop => _stop;
        public string Reason { get; private set; } = "";

        public bool TakeReload()
        {
            long at = Interlocked.Read(ref _reloadAt);
            if (at < 0 || Environment.TickCount64 < at) return false;
            Interlocked.CompareExchange(ref _reloadAt, -1, at);
            return true;
        }

        private void Request() => Interlocked.Exchange(ref _reloadAt, Environment.TickCount64 + 200);

        private void Stopping(PosixSignalContext c)
        {
            c.Cancel = true;                                                           // the loop stops and says goodbye to the peers
            Reason = c.Signal.ToString();
            _stop = true;
        }

        public void Dispose()
        {
            foreach (FileSystemWatcher w in _watchers) w.Dispose();
            foreach (PosixSignalRegistration r in _registrations) r.Dispose();
        }
    }

    /// <summary>Windows sleeps in 15.6 ms ticks unless a process asks for 1 ms (timeBeginPeriod); elsewhere nothing to do.</summary>
    private static class WindowsTimer
    {
        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint period);

        public static IDisposable Fine()
        {
            if (!OperatingSystem.IsWindows()) return new Done(null);
            timeBeginPeriod(1);
            return new Done(() => timeEndPeriod(1));
        }

        private sealed class Done : IDisposable
        {
            private Action? _end;
            public Done(Action? end) => _end = end;
            public void Dispose() { _end?.Invoke(); _end = null; }
        }
    }
}

/// <summary>E5.l: timestamped log lines (UTC) to the console and, with <c>--log</c>, appended to a file. Thread safe (the
/// transport's allow callback and signals may log).</summary>
public sealed class ServerLog : IDisposable
{
    private readonly TextWriter _console;
    private readonly StreamWriter? _file;
    private readonly object _gate = new();

    /// <summary>E29.e: the last lines for the admin API.</summary>
    public AdminLog Ring { get; } = new();

    public ServerLog(TextWriter console, string? file, TextWriter error)
    {
        _console = console;
        if (file == null) return;
        try { _file = new StreamWriter(new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.Read)) { AutoFlush = true }; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error.WriteLine($"cannot open the log {file}: {e.Message}; logging to the console only"); }
    }

    public void Write(string line)
    {
        DateTime now = DateTime.UtcNow;
        string text = $"{now:yyyy-MM-dd HH:mm:ss.fff}Z {line}";
        Ring.Add(now, line);
        lock (_gate)
        {
            _console.WriteLine(text);
            _file?.WriteLine(text);
        }
    }

    public void Dispose()
    {
        lock (_gate) _file?.Dispose();
    }
}
