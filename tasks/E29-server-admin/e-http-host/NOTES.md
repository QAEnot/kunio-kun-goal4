# E29.e notes

## Done
- `HostOptions`: `admin-port` (off by default), `admin-token-file` (default `admin-token.txt` next to the config file, else the
  current folder; `ConfigFolder` kept for E29.f's files), `admin-bind` (an IP, default 127.0.0.1); config lines and `Usage`.
- `Admin/AdminToken`: reads the first line, or creates 32 random bytes base64url (43 chars), 0600 on Linux
  (`UnixCreateMode`); logs only `admin token created in <path>`; under 16 chars: `cannot start`.
- `Admin/AdminLog`: ring of 2000 `{seq, time, text}` lines, lock; `ServerLog.Ring` feeds it from every log line.
- `Admin/AdminQueue`: `Run(Func<ServerCore,string>)` → result, or null after 2 s (503 for E29.h's actions); `Drain(core)` on the
  loop thread after `core.Tick()`, in arrival order.
- `Admin/AdminJson`: docs/ADMIN.md §4 by hand with `Utf8JsonWriter` (no reflection, default escaping: non-ASCII as \uXXXX).
  Team `name` is the classic stable id (`TeamRegistry.ClassicNames`) for looks 0-13, else null; `bans`/`shutdownAt` null
  until E29.f/E29.i.
- `Admin/AdminHost`: `WebApplication.CreateSlimBuilder`, logging off, Kestrel limits (64 KiB body, 30 s headers, 16
  connections, no Server header); 127.0.0.1 listens as `ListenLocalhost` (also ::1). Middleware: `Cache-Control: no-store`,
  Host header check (127.0.0.1/localhost/[::1]/bind address with the port, else 421), then on `/api` the limiter (429), the
  bearer token with `FixedTimeEquals` (401, a failure counts). Endpoints: status, players, log (`after`, `limit` ≤ 2000),
  events (SSE: snapshot when its JSON changed, log lines, ping every 15 s, every 250 ms; ends on client abort or stop),
  JSON 404 fallback. `Publish(RoomSnapshot)` with `Volatile.Write`.
- `HostCommand`: token before the transport; the admin host starts after the room opens (port busy: `cannot start`, exit 1);
  a non-loopback bind logs the warning; the loop drains the queue and publishes a snapshot after actions and every 250 ms; a
  re-opened room is published at once; the host stops after the room's goodbye.
- `tests/Game.Server.Tests` (in `Kunio.sln`, root level): `Admin` 7 tests (options, token, log ring, guard 401/421/429,
  status/players/log JSON with no token or room key in it, SSE snapshot + log line, queue on the loop thread + timeout).

## Size (self-contained single-file linux-x64, Release)
36 535 354 → 48 355 546 bytes (+11.8 MB), as measured in E29.a.

## Not checked
- A full `host --admin-port` run with curl: no built classic pack folder on this machine (the client builds it from the ROM
  in memory). The tests run the real Kestrel host over loopback; E29.l's smoke runs the whole server.
