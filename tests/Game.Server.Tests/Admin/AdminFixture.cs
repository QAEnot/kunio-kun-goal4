using System.Net.Http.Headers;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Transport;
using Kunio.Game.Server.Admin;

namespace Kunio.Game.Server.Tests.Admin;

/// <summary>A room on a memory network with one welcomed player ("Вася"), ticked by the caller.</summary>
internal sealed class MemoryRoom
{
    public const string Token = "test-token-0123456789abcdef", RoomKeyText = "secret-room-key-42", Version = "0.9.0";

    public readonly MemoryNetwork Network = new(3);
    public readonly MemoryTransport Server;
    public readonly ServerCore Core;
    private readonly List<MemoryTransport> _clients = new();

    /// <summary>E29.i: the messages the welcomed clients received, by name.</summary>
    public readonly List<(string Name, Message Message)> Got = new();

    public MemoryRoom()
    {
        Server = Network.CreateEndpoint();
        var options = new ServerOptions(RoomKey.FromText(RoomKeyText), Version, new byte[32], () => Network.Now,
            (_, _) => throw new NotSupportedException()) { RoomName = "Admin test" };
        Core = new ServerCore(Server, options);
        Assert.Equal(HandshakeState.Welcomed, Join("Вася").State);
    }

    /// <summary>A client's handshake with <paramref name="key"/>, pumped until it is welcomed or refused.</summary>
    public ClientHandshake Join(string name, string key = RoomKeyText)
    {
        MemoryTransport client = Network.CreateEndpoint();
        _clients.Add(client);
        int peer = Network.Connect(client, Server);
        var handshake = new ClientHandshake(client, peer, RoomKey.FromText(key), Version, name, () => Network.Now);
        client.Connected += _ => handshake.Begin();
        client.Received += (p, _, data) =>
        {
            if (handshake.State == HandshakeState.Welcomed)
            {
                try { Got.Add((name, MessageCodec.Read(data.Span))); }
                catch (FormatException) { }
            }
            else handshake.OnReceived(p, data.Span);
        };
        for (int i = 0; i < 300 && handshake.State != HandshakeState.Welcomed && handshake.RejectReason == null; i++) Pump(1);
        return handshake;
    }

    public void Pump(int ms)
    {
        for (int i = 0; i < ms; i++)
        {
            Network.Advance(1);
            Core.Tick();
            foreach (MemoryTransport c in _clients) c.Poll();
        }
    }
}

/// <summary>An admin host over a <see cref="MemoryRoom"/> with a loop thread that ticks the room, drains the queue and publishes,
/// as HostCommand does. <see cref="OnLoop"/> runs test code between loop iterations.</summary>
internal sealed class AdminServer : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Thread _thread;

    private AdminServer(MemoryRoom room, AdminHost host, LiveConfig? live, List<string> log)
    {
        Log = log;
        Room = room;
        Host = host;
        Live = live;
        Http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{host.Port}/"), Timeout = TimeSpan.FromSeconds(10) };
        Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MemoryRoom.Token);
        _thread = new Thread(() =>
        {
            while (!_stop.IsCancellationRequested)
            {
                lock (_gate)
                {
                    room.Pump(1);
                    host.Queue.Drain(room.Core);
                    CountdownEnd end = host.Countdown.Tick(room.Core);                  // E29.i, as HostCommand does
                    if (end == CountdownEnd.Restart) room.Core.Shutdown();
                    if (end != CountdownEnd.None) Ends.Add(end);
                    host.Publish(room.Core.AdminSnapshot());
                }

                Thread.Sleep(1);
            }
        }) { IsBackground = true };
        _thread.Start();
    }

    public MemoryRoom Room { get; }
    public AdminHost Host { get; }
    public LiveConfig? Live { get; }
    public HttpClient Http { get; }
    public List<string> Log { get; }
    public List<CountdownEnd> Ends { get; } = new();

    public static async Task<AdminServer> Start(LiveConfig? live = null, List<string>? log = null, int port = 0)
    {
        var room = new MemoryRoom();
        live?.Prepare(room.Core);
        var info = new AdminServerInfo { Version = MemoryRoom.Version, Protocol = 6, StartedAt = DateTime.UtcNow, Port = 7777 };
        log ??= new List<string>();
        var ring = new AdminLog();
        room.Core.Log += line => ring.Add(DateTime.UtcNow, "room 1: " + line);
        var host = new AdminHost("127.0.0.1", port, MemoryRoom.Token, info, ring, live, l => { lock (log) log.Add(l); ring.Add(DateTime.UtcNow, l); });
        await host.StartAsync();
        host.Publish(room.Core.AdminSnapshot());
        return new AdminServer(room, host, live, log);
    }

    public T OnLoop<T>(Func<MemoryRoom, T> f)
    {
        lock (_gate) return f(Room);
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _thread.Join();
        await Host.DisposeAsync();
    }
}
