using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Server.Admin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Kunio.Game.Server.Admin;

/// <summary>
/// E29.e (docs/ADMIN.md §2-5): the admin API on ASP.NET Core (Kestrel). It listens on loopback (or <c>--admin-bind</c>), checks the
/// <c>Host</c> header (421) and the bearer token (401, <see cref="AttemptLimiter"/> per address: 429), and serves what the loop
/// thread published: <see cref="Publish"/> stores an immutable <see cref="RoomSnapshot"/>, <see cref="Queue"/> carries actions to the
/// loop. HTTP threads never touch the room.
/// </summary>
public sealed partial class AdminHost : IAsyncDisposable
{
    public const int SnapshotMs = 250, PingMs = 15_000, MaxConnections = 16, MaxBodyBytes = 64 * 1024;

    private readonly WebApplication _app;
    private readonly byte[] _token;
    private readonly AdminServerInfo _server;
    private readonly AttemptLimiter _limiter = new(10, 60_000);
    private readonly object _limiterGate = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly string _bind;
    private readonly LiveConfig? _live;
    private readonly Action<string>? _audit;
    private RoomSnapshot? _room;
    private HashSet<string> _hosts = new();

    /// <param name="live">The live config for the room, key, ban, allowlist and state endpoints (E29.f); null leaves them out.</param>
    /// <param name="audit">Writes the server log's refused-action lines.</param>
    public AdminHost(string bind, int port, string token, AdminServerInfo server, AdminLog log, LiveConfig? live = null,
        Action<string>? audit = null)
    {
        _live = live;
        _audit = audit;
        _token = Encoding.UTF8.GetBytes(token);
        _server = server;
        _bind = bind;
        Countdown = new AdminCountdown(() => _clock.ElapsedMilliseconds);
        server.Countdown = () => Countdown.Running is AdminCountdown.Ends e ? (e.Kind, e.At) : null;
        Log = log;
        IPAddress address = IPAddress.Parse(bind);
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory, Args = Array.Empty<string>() });
        builder.Logging.ClearProviders();
        builder.Services.Configure<Microsoft.Extensions.Hosting.HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(2));
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.AddServerHeader = false;
            k.Limits.MaxRequestBodySize = MaxBodyBytes;
            k.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(30);
            k.Limits.MaxConcurrentConnections = MaxConnections;
            if (address.Equals(IPAddress.Loopback) && port != 0) k.ListenLocalhost(port);   // 127.0.0.1 and ::1
            else k.Listen(address, port);
        });
        _app = builder.Build();
        _app.Use(Guard);
        Routes(_app);
    }

    public AdminQueue Queue { get; } = new();

    /// <summary>E29.i: the shutdown or restart countdown; the loop ticks it after the queue.</summary>
    public AdminCountdown Countdown { get; }
    public AdminLog Log { get; }

    /// <summary>The bound TCP port (the given one, or the one chosen for port 0), once started.</summary>
    public int Port { get; private set; }

    /// <summary>True when the address is not a loopback one (the owner logs the warning of docs/ADMIN.md §1).</summary>
    public static bool Exposed(string bind) => !IPAddress.IsLoopback(IPAddress.Parse(bind));

    public async Task StartAsync()
    {
        await _app.StartAsync().ConfigureAwait(false);
        var uri = new Uri(_app.Urls.First());
        Port = uri.Port;
        var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            $"127.0.0.1:{Port}", $"localhost:{Port}", $"[::1]:{Port}",
        };
        IPAddress address = IPAddress.Parse(_bind);
        hosts.Add(address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? $"[{address}]:{Port}" : $"{address}:{Port}");
        _hosts = hosts;
    }

    /// <summary>The loop thread publishes the room (every <see cref="SnapshotMs"/> and after every action).</summary>
    public void Publish(RoomSnapshot room) => Volatile.Write(ref _room, room);

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }

    // Host header (421), then the token on /api (401, 429); every answer: no-store.
    private async Task Guard(HttpContext ctx, Func<Task> next)
    {
        ctx.Response.Headers.CacheControl = "no-store";
        ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!_hosts.Contains(ctx.Request.Host.Value ?? ""))
        {
            await Error(ctx, 421, "host", "Use 127.0.0.1, localhost or [::1] with the admin port.");
            return;
        }

        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            string address = ctx.Connection.RemoteIpAddress?.ToString() ?? "?";
            long now = _clock.ElapsedMilliseconds;
            bool blocked;
            lock (_limiterGate) blocked = _limiter.Blocked(address, now);
            if (blocked)
            {
                await Error(ctx, 429, "attempts", "Too many wrong tokens; wait a minute.");
                return;
            }

            if (!Authorized(ctx.Request.Headers.Authorization.ToString()))
            {
                lock (_limiterGate) _limiter.Fail(address, now);
                await Error(ctx, 401, "token", "The admin token is missing or wrong.");
                return;
            }
        }

        await next();
    }

    private bool Authorized(string header)
    {
        const string prefix = "Bearer ";
        if (!header.StartsWith(prefix, StringComparison.Ordinal)) return false;
        byte[] given = Encoding.UTF8.GetBytes(header[prefix.Length..].Trim());
        return CryptographicOperations.FixedTimeEquals(given, _token);
    }

    private void Routes(WebApplication app)
    {
        app.MapGet("/api/status", (HttpContext ctx) => Room(ctx, room => AdminJson.Status(_server, room)));
        app.MapGet("/api/players", (HttpContext ctx) => Room(ctx, room => AdminJson.Players(_server, room)));
        app.MapGet("/api/log", (HttpContext ctx) =>
        {
            long after = Query(ctx, "after", 0, long.MaxValue, 0);
            int limit = (int)Query(ctx, "limit", 1, AdminLog.Capacity, 200);
            IReadOnlyList<AdminLogLine> lines = Log.After(after, limit);
            long next = lines.Count > 0 ? lines[^1].Seq + 1 : Math.Max(after + 1, 1);
            return Json(ctx, 200, AdminJson.Log(lines, next));
        });
        app.MapGet("/api/events", Events);
        Actions(app);
        app.MapGet("/", (HttpContext ctx) => Page(ctx, "index.html"));
        app.MapGet("/{file}", (HttpContext ctx, string file) => Page(ctx, file));
        app.MapFallback((HttpContext ctx) => Error(ctx, 404, "notFound", "No such page."));
    }

    // E29.g: the panel's embedded files (web/<name>); they hold no data, so they need no token.
    private static async Task Page(HttpContext ctx, string file)
    {
        string? type = Path.GetExtension(file) switch
        {
            ".html" => "text/html; charset=utf-8", ".js" => "text/javascript; charset=utf-8", ".css" => "text/css; charset=utf-8", _ => null,
        };
        using Stream? stream = type == null ? null : typeof(AdminHost).Assembly.GetManifestResourceStream("web/" + file);
        if (stream == null)
        {
            await Error(ctx, 404, "notFound", "No such page.");
            return;
        }

        ctx.Response.ContentType = type;
        await stream.CopyToAsync(ctx.Response.Body);
    }

    private Task Room(HttpContext ctx, Func<RoomSnapshot, string> json)
    {
        RoomSnapshot? room = Volatile.Read(ref _room);
        return room == null ? Error(ctx, 503, "starting", "The room is not published yet.") : Json(ctx, 200, json(room));
    }

    // Server-sent events: a snapshot when it changed (at most every 250 ms), the new log lines, a ping comment every 15 s.
    private async Task Events(HttpContext ctx)
    {
        CancellationToken stop = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted, _app.Lifetime.ApplicationStopping).Token;
        ctx.Response.ContentType = "text/event-stream";
        ctx.Response.Headers["X-Accel-Buffering"] = "no";
        long seq = Log.Last;
        string last = "";
        long pinged = _clock.ElapsedMilliseconds;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var text = new StringBuilder();
                if (Volatile.Read(ref _room) is RoomSnapshot room)
                {
                    string snapshot = AdminJson.Snapshot(_server, room);
                    if (snapshot != last)
                    {
                        text.Append("event: snapshot\ndata: ").Append(snapshot).Append("\n\n");
                        last = snapshot;
                    }
                }

                foreach (AdminLogLine line in Log.After(seq, 200))
                {
                    text.Append("event: log\ndata: ").Append(AdminJson.LogLine(line)).Append("\n\n");
                    seq = line.Seq;
                }

                if (_clock.ElapsedMilliseconds - pinged >= PingMs)
                {
                    text.Append(": ping\n\n");
                    pinged = _clock.ElapsedMilliseconds;
                }

                if (text.Length > 0)
                {
                    await ctx.Response.WriteAsync(text.ToString(), stop);
                    await ctx.Response.Body.FlushAsync(stop);
                }

                await Task.Delay(SnapshotMs, stop);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static long Query(HttpContext ctx, string name, long min, long max, long fallback) =>
        long.TryParse(ctx.Request.Query[name].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out long v)
            ? Math.Clamp(v, min, max) : fallback;

    internal static Task Error(HttpContext ctx, int status, string code, string message) => Json(ctx, status, AdminJson.Error(code, message));

    internal static Task Json(HttpContext ctx, int status, string json)
    {
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        return ctx.Response.WriteAsync(json);
    }
}
