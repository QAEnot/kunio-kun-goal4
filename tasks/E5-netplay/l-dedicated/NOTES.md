# E5.l notes: dedicated server

## Files
- `src/Game.Server/HostCommand.cs`: `host`, the loop (ServerCore.Tick every 1 ms, `timeBeginPeriod(1)` on Windows), signals
  (SIGTERM/SIGINT/SIGQUIT stop, SIGHUP reload except on Windows), allowlist file watcher (200 ms debounce), new room on `RoomClosed`,
  `ServerLog` (UTC timestamps, console + optional `--log` file).
- `src/Game.Server/HostOptions.cs`: options and `--config` (`name value` lines, `#` comments, paths relative to the file, CLI wins).
- `src/Game.Server/Allowlist.cs`: IPv4/IPv6/CIDR (`System.Net.IPNetwork`, .NET 8), IPv4-mapped IPv6 checked as IPv4.
- `src/Game.Server/ProbeCommand.cs`: `probe`, the loopback/remote client check (handshake, first LobbyState, optional pack hash).
- `src/Game.Server/Program.cs`, `Game.Server.csproj` (single file self-contained when a RID is given, workstation non-concurrent GC).
- Game.Net: `ServerOptions.AdminName`, `ServerOptions.MaxPlayers` → `ServerHandshake.MaxPlayers`; `ServerCore.Shutdown()`;
  `Hello.CurrentGameVersion = "0.1.0"`.
- `deploy/Dockerfile` (+ `Dockerfile.dockerignore`), `deploy/kunio-server.service`, `deploy/server.conf`, `deploy/README.md`.
- `tests/Game.Net.Tests/Server/DedicatedOptionsTests.cs` (4 tests); `docs/NETPLAY.md` §11 implementation paragraph.

## Decisions (with reasons)
- Defaults `--port 7777`, `--key-file key.txt`, `--pack packs/classic` (developer 2026-11-27: sane defaults; the server starts with
  no options in a prepared folder). The key is the key file's first line, trimmed.
- `--config` added (developer 2026-11-27: "one config file"); not in the card's option list.
- `--name` (room name) added: the lobby shows one and the card had no way to set it.
- `--admin <name>`: the player who authenticates with that name becomes host even if somebody joined first. It is not a secret
  (everybody has the key); documented as ordering, not security.
- `--max-players` caps player ids (kept 5-minute slots count, spectators count): Reject(Full) after.
- Room closed (everybody gone 5 min, E5.q) → a fresh room (room id + 1) on the same port after the 1 s linger; peers still in the
  handshake are disconnected. Reason: a service should keep serving without an operator.
- Stop (SIGTERM/Ctrl+C) → `ServerCore.Shutdown`: the running match ends without a result (as everybody gone), Leave(ServerShutdown)
  to all, ticks until the peers are gone or 1.2 s, exit 0.
- A bad allowlist at start = exit 1; on reload it is ignored and the old list stays (a typo must not lock everybody out or in).
- Refused addresses are logged at most once a minute per address (no log flood).
- The Docker image is framework-dependent on `runtime:8.0` (card), non-root `app`, pack mounted at `/data`, never copied: the
  dockerignore sends only the server's four projects (no ROM, packs, artifacts).
- systemd: `DynamicUser`, `ProtectSystem=strict`, `DOTNET_BUNDLE_EXTRACT_BASE_DIR=/tmp/kunio` (single-file native libs need a
  writable folder; a dynamic user has no home), `ExecReload` = SIGHUP, `LogsDirectory=kunio`.

## Verification
- `host --help` → usage, exit 0; `--port 0` / `--bogus 1` / unknown config line → exit 2 with the reason; missing key file → exit 1.
- Local run (Release build, pack `artifacts/packs/classic`, gameplay hash e65c45192a714cf3...):
  - `probe` with the key and `--pack`: welcomed (room 1, player 1, phase Room), "the pack's gameplay hash is the server's", 0.7 s, exit 0.
  - wrong key: `handshake failed: BadKey`, exit 1; server log "handshake failed: BadKey", key not in the log.
  - allowlist edited to `10.0.0.0/8` while running: reloaded (1 entry), probe "no answer ... (ConnectionRejected)", log "refused
    127.0.0.1"; edited back to `127.0.0.0/8` + `::1`: reloaded, probe welcomed; edited to `bad line`: "not reloaded, the previous
    one stays".
  - `--config` file with relative paths, a comment after a value, `max-players 1`: loaded and used.
- `dotnet publish -r linux-x64` → `Kunio.Game.Server` 36.4 MB; `-r win-x64` → `.exe` 35.4 MB; the win-x64 single file ran `host`
  with defaults (key.txt in cwd) and `probe`: welcomed; working set 70 MB.
- Tests: `DedicatedOptionsTests` 4/4 (admin joins later → host; without admin the first stays; max 2 → third Reject(Full);
  Shutdown mid-match → match ended, phase Room, Leave(ServerShutdown) to both, RoomClosed, idempotent). Game.Net suite: see finish.

## Not verified here (no Docker or WSL on this machine)
- `docker build` of `deploy/Dockerfile`, the systemd unit, SIGHUP/SIGTERM delivery on Linux. Ctrl+C from Git Bash does not reach
  a Windows console process, so the graceful stop was checked by the unit test only.

## Open questions / handoff
- The game version string `0.1.0` is a constant; E5.m's client must send `Hello.CurrentGameVersion`.
- Several rooms per process (a room list) are not planned; one process = one room, one port.
- E5.m: the in-client host can reuse `ServerOptions` the same way (no allowlist).
