using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using Kunio.Client.Boot;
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
public static class NetSession
{
    public const int DefaultPort = 7777;

    private static readonly Stopwatch s_watch = Stopwatch.StartNew();

    public static long Now => s_watch.ElapsedMilliseconds;

    public static NetClient? Client { get; private set; }
    public static ServerThread? Host { get; private set; }

    /// <summary>The tap of <see cref="Client"/>'s running match (the picture's source), null outside a match.</summary>
    public static TappedNetMatch? Tap { get; private set; }

    /// <summary>Log lines of the client and the host, newest last (the lobby shows the tail).</summary>
    public static readonly List<string> Log = new();

    /// <summary>Smoke (<c>--smoke-netplay</c>): more in-process clients, ticked with <see cref="Client"/>, and a pilot per client.</summary>
    public static readonly List<NetClient> Extra = new();
    public static readonly List<LobbyPilot> Pilots = new();
    public static double SmokeSeconds { get; set; }

    /// <summary>Confirmed-state hashes by client (the own client first) and the host's (smoke check).</summary>
    public static readonly List<Dictionary<int, ulong>> ClientHashes = new();
    public static readonly Dictionary<int, ulong> HostHashes = new();

    public static string GameplayHashText => KunioSession.Content?.GameplayHash ?? "";

    /// <summary>Starts the in-client host on <paramref name="port"/> (0: a free one) with the loaded pack.</summary>
    public static ServerThread StartHost(int port, string key, string roomName)
    {
        StopHost();
        var prg = KunioSession.Prg ?? throw new InvalidOperationException("No game data loaded.");
        byte[] hash = Convert.FromHexString(GameplayHashText);
        Host = ServerThread.Start(port, clock => new ServerOptions(RoomKey.FromText(key), Hello.CurrentGameVersion, hash, clock,
            (config, seed) => ClassicNetMatch.Create(prg, config, seed))
        {
            RoomName = roomName,
            // E23: the room's super shots are the host's setting.
            Config = new Kunio.Game.Core.Flow.MatchConfig(humans0: 0, humans1: 0, shotRule: new Kunio.Client.Settings.SettingsStore().Load().ShotRule),
            KitTable = KunioSession.SpriteImage is { } image ? Kunio.Game.Net.Lobbies.KitTable.From(image) : null,   // E20.k: T358's kit table
        });
        Host.Hashed += (step, h) => { lock (HostHashes) HostHashes[step] = h; };
        AddLog($"hosting on UDP {Host.Port}");
        return Host;
    }

    /// <summary>The last room joined and its reconnect token (E5.k: the slot is kept 5 minutes after a drop), for "Reconnect".</summary>
    public static (string Address, int Port, string Key, string Name, byte[] Token)? LastRoom { get; private set; }

    /// <summary>Connects <see cref="Client"/> to <paramref name="address"/>:<paramref name="port"/>; with <paramref name="token"/> it asks for
    /// its kept slot back (§10).</summary>
    public static NetClient Join(string address, int port, string key, string name, byte[]? token = null)
    {
        Leave(stopHost: false);
        NetClient client = Connect(address, port, key, name, token);
        Client = client;
        client.LobbyChanged += () =>
        {
            if (client.ReconnectToken.Length > 0) LastRoom = (address, port, key, name, client.ReconnectToken);
            SendSavedKit(client);
        };
        return client;
    }

    /// <summary>E20.k: whether the own captain sends the team's saved kit once its team is picked (the smoke sends its own).</summary>
    public static bool SavedKits { get; set; } = true;

    private static (int Team, int Pick)? s_kitSentFor;

    // E20.k: in Team select, once the own side picked its team, its captain sends the team's saved kit (else the side's default)
    // once per pick; the captain changes it later (lobby buttons until E20.l). Again after a stale refusal: until the lobby has it.
    private static void SendSavedKit(NetClient client)
    {
        if (client.Lobby is not { Phase: LobbyPhase.TeamSelect } lobby || client.HumanNumber == 0) { s_kitSentFor = null; return; }
        int own = client.HumanNumber, side = SideOf(own), pick = lobby.Series.Pick(side);
        if (!SavedKits || !lobby.Slots[own - 1].Captain || pick < 0 || s_kitSentFor == (side, pick)) return;
        Kunio.Game.Presentation.Modern.KitPick wanted = MatchKitChoice.Saved(pick)
            ?? Kunio.Game.Presentation.Modern.KitPick.Default(side == lobby.Config.HostTeam ? 0 : 1);
        if (lobby.Pick(side) == wanted) { s_kitSentFor = (side, pick); return; }
        client.Edit(MenuEditKind.Kit, MatchKitChoice.NetPayload(side, wanted));
    }

    /// <summary>Another client of this process (smoke only).</summary>
    public static NetClient JoinExtra(string address, int port, string key, string name)
    {
        NetClient c = Connect(address, port, key, name);
        Extra.Add(c);
        return c;
    }

    private static NetClient Connect(string address, int port, string key, string name, byte[]? token = null)
    {
        var prg = KunioSession.Prg ?? throw new InvalidOperationException("No game data loaded.");
        byte[] hash = Convert.FromHexString(GameplayHashText);
        var hashes = new Dictionary<int, ulong>();
        ClientHashes.Add(hashes);
        NetClient? client = null;
        client = new NetClient(LiteNetTransport.Connect(address, port), RoomKey.FromText(key), Hello.CurrentGameVersion, name, hash,
            KunioSession.Content?.PackList ?? "", () => Now, start =>
            {
                var tap = new TappedNetMatch(ClassicNetMatch.Create(prg, start.Config, start.Seed));
                if (ReferenceEquals(client, Client)) Tap = tap;
                return tap;
            }, token);
        client.Log += line => AddLog($"{name}: {line}");
        client.MatchStarted += m => m.Session.StepConfirmed += (step, h) => { if ((step + 1) % ServerCore.HashInterval == 0) hashes[step] = h; };
        client.MatchEnded += () => { if (ReferenceEquals(client, Client)) Tap = null; };
        return client;
    }

    /// <summary>Ticks every client of this process with <paramref name="pad"/> for the own one (extras: the pilots' none), drains the
    /// host's log and steps the pilots.</summary>
    public static void Tick(byte pad)
    {
        Client?.Tick(pad);
        for (int i = 0; i < Extra.Count; i++) Extra[i].Tick(SmokePad(i + 1));
        for (int i = 0; i < Pilots.Count; i++)
            if (i != 0 || !NetSmoke.HoldsOwnPilot) Pilots[i].Step();          // E20.f: the host's pilot waits for the smoke's kit
        while (Host != null && Host.TryTakeLog(out string line)) AddLog("host: " + line);
    }

    /// <summary>A changing pad for the smoke's clients (directions and A/B, never Start or Select).</summary>
    public static byte SmokePad(int client)
    {
        long t = Now / 400 + client * 7;
        return (byte)(new byte[] { 0x01, 0x02, 0x08, 0x04, 0x81, 0x42, 0x00, 0x09 }[t % 8]);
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
        if (Client is { Stage: not NetClientStage.Closed }) LastRoom = null;     // quitting frees the slot: nothing to reconnect to
        Client?.Quit();
        Client?.Dispose();
        Client = null;
        Tap = null;
        foreach (NetClient c in Extra) { c.Quit(); c.Dispose(); }
        Extra.Clear();
        Pilots.Clear();
        if (stopHost) StopHost();
    }

    private static void StopHost()
    {
        Host?.Dispose();
        Host = null;
    }

    /// <summary>The side (0: odd numbers, 1: even) of a human number.</summary>
    public static int SideOf(int number) => (number - 1) % 2;
}
