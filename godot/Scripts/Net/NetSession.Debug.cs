using System;
using System.Collections.Generic;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Transport;

namespace Kunio.Client.Net;

/// <summary>
/// E31.e (developer 2026-12-17): the local netplay debug room. <see cref="StartDebug"/> hosts in this process on a free port with a
/// random key and joins the player; once the player is welcomed (so the player captains side 0 and the first bot side 1, E24) the bots
/// join, each a real <see cref="NetClient"/> over UDP loopback wrapped in a <see cref="LagTransport"/> with its ping, jitter and loss
/// (<see cref="DebugBot.Lag"/>, changeable while connected). In the match each bot's pad comes from its <see cref="PadBot"/>.
/// <para>E31.f: in the lobby the player decides for everybody: the lobby's screens draw and send for <see cref="Acting"/>, the player's
/// own client or a bot captain's. It follows the captain the room waits for (<see cref="DebugControl"/>) and <see cref="NextActing"/>
/// switches it by hand. Whoever decides nothing is readied by a <see cref="DebugFollower"/>. The server sees ordinary clients.</para>
/// </summary>
public static partial class NetSession
{
    /// <summary>E31.e: one bot of the debug room.</summary>
    public sealed class DebugBot
    {
        public DebugBot(string name, BotLag lag, int seed)
        {
            Name = name;
            Values = lag.Clone();
            Pad = new PadBot(seed);
            Seed = seed;
        }

        public string Name { get; }
        public BotLag Values { get; }
        public PadBot Pad { get; }
        public int Seed { get; }

        /// <summary>Null until the bot joins (after the player is welcomed).</summary>
        public NetClient? Client { get; internal set; }
        public LagTransport? Lag { get; internal set; }
        internal DebugFollower? Follower { get; set; }

        /// <summary>Ticks with a button or direction pressed (the smoke checks the bot plays).</summary>
        public int Pressed { get; internal set; }

        /// <summary>Changes the bot's link at once (E31.f: from the lobby).</summary>
        public void Set(int ping, int jitter, int loss)
        {
            Values.Ping = ping;
            Values.Jitter = jitter;
            Values.Loss = loss;
            Lag?.Set(ping, jitter, loss);
        }
    }

    /// <summary>E31.e: the debug room's bots (empty outside a debug room).</summary>
    public static readonly List<DebugBot> Bots = new();

    /// <summary>E31.e: the debug room's port and key, null outside one.</summary>
    public static (int Port, string Key)? DebugRoom { get; private set; }

    private static NetClient? s_acting;
    private static DebugControl s_control = new();
    private static DebugFollower? s_ownFollower;
    private static int s_next;

    /// <summary>E31.f: the client the lobby's screens draw and send for: <see cref="Client"/>, in a debug room's lobby also a bot
    /// captain's.</summary>
    public static NetClient? Acting => s_acting ?? Client;

    /// <summary>E31.f: how often the control moved to another captain (the smoke checks it).</summary>
    public static int ActingSwitches { get; private set; }

    /// <summary>E31.f: every bot of the debug room is in the lobby (true outside one): the draft may be closed.</summary>
    public static bool BotsPresent
    {
        get
        {
            foreach (DebugBot bot in Bots) if (bot.Client?.Lobby == null) return false;
            return true;
        }
    }

    /// <summary>E31.f: the control goes to the other captain, or back to the player when the player is none.</summary>
    public static void NextActing()
    {
        if (DebugRoom == null || Client is not { Lobby: { } lobby } own) return;
        int acting = Acting!.PlayerId, first = DebugControl.Captain(lobby, 0), second = DebugControl.Captain(lobby, 1);
        s_next = acting == first ? second : acting == second && own.PlayerId != first && own.PlayerId != second ? own.PlayerId : first;
    }

    // The player decides in the lobby only; in the match the control is the player's own. A switch waits until that client has the
    // newest LobbyState (a lagging bot's screen would open on the last phase).
    private static void StepActing(NetClient own)
    {
        if (own.Stage != NetClientStage.Lobby || own.Lobby is not { } lobby) { s_acting = null; s_next = 0; return; }
        int suggested = BotsPresent ? s_control.Suggest(lobby, Acting!.PlayerId) : 0;
        if (suggested != 0) s_next = suggested;
        if (s_next == 0) return;
        NetClient? to = own.PlayerId == s_next ? own : Bots.Find(b => b.Client?.PlayerId == s_next)?.Client;
        if (to != null && to.Lobby?.Revision != lobby.Revision) return;
        s_next = 0;
        if (to == null || ReferenceEquals(to, Acting)) return;
        s_acting = ReferenceEquals(to, own) ? null : to;
        ActingSwitches++;
        AddLog($"debug: acting for {to.Name}");
    }

    private static void LeaveDebug()
    {
        foreach (DebugBot bot in Bots) { bot.Client?.Quit(); bot.Client?.Dispose(); }
        Bots.Clear();
        DebugRoom = null;
        s_acting = null;
        s_ownFollower = null;
        s_next = ActingSwitches = 0;
        s_control = new DebugControl();
    }

    /// <summary>E31.e: hosts the debug room and joins <paramref name="player"/>; the first <see cref="DebugRoomSettings.Count"/> of
    /// <paramref name="names"/> join as bots when the player is welcomed.</summary>
    public static void StartDebug(DebugRoomSettings settings, IReadOnlyList<string> names, string player, int seed)
    {
        Leave();
        string key = "debug-" + Guid.NewGuid().ToString("N").Substring(0, 8);
        ServerThread host = StartHost(0, key, (player.Length <= 20 ? player : player.Substring(0, 20)) + "'s debug room", debug: true);
        Join("127.0.0.1", host.Port, key, player);
        DebugRoom = (host.Port, key);
        for (int i = 0; i < settings.Count; i++) Bots.Add(new DebugBot(names[i], settings.Bots[i], seed + i + 1));
        AddLog($"debug room: {settings.Count} bots, UDP {host.Port}");
    }

    private static void TickBots()
    {
        if (DebugRoom is not { } room) return;
        bool welcomed = Client is { PlayerId: not 0 };
        for (int i = 0; i < Bots.Count; i++)
        {
            DebugBot bot = Bots[i];
            if (bot.Client == null)
            {
                if (!welcomed) continue;
                JoinBot(bot, room.Port, room.Key);
            }
            byte pad = bot.Pad.Pad(bot.Client!);
            if (pad != 0) bot.Pressed++;
            bot.Client!.Tick(pad);
            bot.Follower!.Step();
        }
        if (Client is not { } own) return;
        (s_ownFollower ??= new DebugFollower(own, () => Now, endsBreaks: false)).Step();
        StepActing(own);
    }

    private static void JoinBot(DebugBot bot, int port, string key)
    {
        BotLag v = bot.Values;
        bot.Client = Connect("127.0.0.1", port, key, bot.Name, tapped: false,
            wrap: udp => bot.Lag = new LagTransport(udp, () => Now, bot.Seed, v.Ping, v.Jitter, v.Loss));
        bot.Follower = new DebugFollower(bot.Client, () => Now, endsBreaks: true);
        AddLog($"debug bot {bot.Name}: ping {v.Ping} ms, jitter {v.Jitter} ms, loss {v.Loss} %");
    }
}
