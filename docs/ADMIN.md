# Server administration (admin API, web panel, CLI)

E29. The developer, 2026-12-16: the dedicated server is managed through a **web panel built into the server and a CLI over the
same API**; access **only through an SSH tunnel**; one room per server for now; server notices to the players (no chat); bans by
IP and by name kept across restarts; live config without rewriting `server.conf`. The netplay protocol is [NETPLAY.md](NETPLAY.md); this file adds an operator
channel next to it and changes nothing for the players except §9 (notices, new close reasons).

E37 removes the old `--admin <name>` option. Delete it from the launch command or remove the
`admin <name>` line from server.conf before starting the server. Legacy configs stop with a migration
message. The first player is initially the lobby host. To transfer control, enable the loopback API,
use `Kunio.Game.Server admin players`, verify the player ID with the intended person and run
`Kunio.Game.Server admin host <id>`. Duplicate display names do not affect host selection.
The host role never grants API access. The `--admin-port` and token settings still work.

The listen server (in-client host) has no admin port; its host keeps the in-game host controls.

## 1. Options and files

New `host` options (also as `server.conf` lines without the dashes, NETPLAY.md §11):

| Option | Default | Meaning |
|---|---|---|
| `--admin-port <n>` | off | TCP port of the admin API and panel (suggested 7780). Without it nothing listens and the other admin options are ignored. |
| `--admin-token-file <file>` | `admin-token.txt` | The bearer token, first line. Missing file: the server creates it with 32 random bytes in base64url (43 characters), owner-only permissions on Linux (0600), and logs `admin token created in <path>` (never the token). An empty or shorter than 16 characters token: `cannot start` (exit 1). |
| `--admin-bind <addr>` | `127.0.0.1` | Listening address. `127.0.0.1` also listens on `::1`. Any non-loopback address logs `warning: the admin API listens on <addr>; publish it to loopback only` (the Docker image uses `0.0.0.0` inside the container, published as `127.0.0.1:7780:7780`). |

Files next to the config file (or the current folder without `--config`):

- `deny.txt`: bans (§6). One entry per line: `<kind> <value> [expires <ISO-8601 UTC>] [# reason]`, kinds `ip` (an IPv4/IPv6
  address or CIDR) and `name` (a player name, compared case-insensitively after trimming). Written atomically (temp file +
  rename) by the server; an operator may edit it by hand, it is reloaded on change like the allowlist.
- `admin-state.json`: the live changes made through the API (room name, max players, locked, shot rule, skill rule), written atomically.
  Precedence at start: **command line > admin-state.json > server.conf**. `server.conf` is never rewritten. `DELETE /api/state`
  (CLI `reset-state`) removes the file; the values of the command line and server.conf apply from the next start.
- The room key file (`--key-file`) is rewritten only by key rotation (§6).

## 2. Security

- **Loopback only.** Remote access is an SSH tunnel: `ssh -N -L 7780:127.0.0.1:7780 user@vds`, then `http://127.0.0.1:7780/`.
  No TLS in the server (the tunnel encrypts). Deploy docs never open the admin port in a firewall (E29.k).
- **Token.** Every `/api/*` request needs `Authorization: Bearer <token>`; compared with `CryptographicOperations.FixedTimeEquals`.
  The token is not the room key and never appears in a response or a log line. A wrong token: 401; `AttemptLimiter(10, 60 000)` per
  address, past the limit 429 until the window passes (through a tunnel every request comes from 127.0.0.1, so the limit is
  effectively global).
- **Browser side.** The panel's static files need no token (they hold no data). Requests are checked for a `Host` header of
  `127.0.0.1:<port>`, `localhost:<port>` or `[::1]:<port>` (or the `--admin-bind` address), else 421, so a DNS-rebinding page cannot
  use a browser as a relay. No CORS headers (a cross-origin request with `Authorization` fails its preflight). The token lives in
  the tab's `sessionStorage`. Responses: `Cache-Control: no-store`; the page: `Content-Security-Policy: default-src 'self'`, no
  external scripts, fonts or images.
- **Audit.** Every applied action writes a log line `admin: <action> <arguments>` (`admin: kick 3 'Name' (spam)`), with the
  result when refused (`admin: force-start refused: kit clash`). Secrets are never part of arguments.
- **Player IPs** are shown only through the authenticated API (never to players).

## 3. Threads

`ServerCore` is single-threaded and stays so (NETPLAY.md §11: the host loop ticks it every 1 ms).

- **Snapshot.** The loop builds an immutable `RoomSnapshot` (`ServerCore.AdminSnapshot()`, E29.b) every 250 ms and after every
  applied action, and publishes it with `Volatile.Write`. HTTP threads only read the latest one.
- **Actions.** An HTTP handler puts an `AdminRequest` (action + `TaskCompletionSource<AdminResult>`) into a `ConcurrentQueue`; the
  loop drains the queue after `core.Tick()` and completes each request on the loop thread. The handler waits at most 2 s (else 503
  `timeout`; the action may still apply and is in the log). Actions are applied in arrival order. At most 16 actions wait for a tick.
  A full queue returns 503 immediately without enqueueing. Check the log before retrying a 503.
  Authentication failure tracking expires unused addresses across the sliding window. At the 4096-address
  limit, new sources wait for space. The same address budget applies independently to direct handshakes.
- **Log.** `ServerLog` also writes into a ring buffer of 2 000 lines, each `{ seq, time, text }` (`seq` from 1, increasing for the
  life of the process; `time` UTC ISO-8601). Thread-safe (a lock; lines are short).
- **Room reopen** (RoomClosed, restart, NETPLAY.md §11): the admin host keeps running and works on the new `ServerCore`; the
  snapshot's `room.id` changes.

## 4. Data (JSON)

Names are camelCase; enumerations are lower-case strings; times are UTC ISO-8601; durations in milliseconds; absent values `null`.

`GET /api/status`:
```json
{
  "server": { "version": "0.1.1", "protocol": 6, "startedAt": "2026-12-16T12:00:00Z", "uptimeMs": 3600000,
              "port": 7777, "content": "classic@1.0.0, my-teams@1.0.3", "gameplayHash": "e65c4519...", "allowlist": 3,
              "bans": 2, "shutdownAt": null },
  "room": { "id": 1, "name": "Kunio", "phase": "tactics", "revision": 57, "locked": false, "maxPlayers": 32,
            "hostPlayerId": 1, "players": 5, "humans": 4, "spectators": 1, "keptSlots": 0,
            "settings": { "mode": "minibattle", "winTarget": 5, "goalReplays": true, "replaySeconds": 5, "replaySlowdown": 4, "halfSeconds": 180, "overtime": true, "overtimeSeconds": 60, "penalties": true,
                          "botSpeed": "normal", "humidity": 40, "rain": 0, "wind": 1, "surface": "grass", "lightning": 0,
                          "tornado": 0, "autoban": false, "autobanCount": 0, "captainMayMoveHumans": false,
                          "allowSameTeam": false, "view": "wide", "shots": "hack",
                          "skills": "hack" },
            "teams": [ { "team": 3, "name": "Италия", "captain": 1, "ready": true, "kit": "default" },
                       { "team": 7, "name": "Бразилия", "captain": 2, "ready": false, "kit": "away" } ],
            "series": { "games": 2, "wins": [1, 1] } },
  "match": { "step": 4210, "paused": false, "breakHeld": false, "teamWaits": [false, false],
             "half": 2, "clockSeconds": 95, "score": [1, 2], "lateInputs": 3, "resyncs": 0 }
}
```
`match` is `null` outside the Match phase. `half`, `clockSeconds` and `score` come only from RAM addresses already documented in
Game.Core (E29.b); a value without a documented address is `null` and noted in E29.b's NOTES.

`GET /api/players`: `[ player ]`, ordered by player id:
```json
{ "id": 3, "name": "Вася", "address": "203.0.113.7", "joinedAt": "...", "number": 5, "side": 0, "position": 2,
  "captain": false, "host": false, "role": "player", "health": "active", "waitingToJoin": false, "rttMs": 41,
  "packMatches": true, "keptUntil": null }
```
- `number` human number 1-12 or `null`; `side` 0/1 and `position` 0-5 (5 = keeper) when drafted, else `null`.
- `role`: `player` (holds a number), `list` (in the draft's common list), `spectator` (no number outside the Room, or another pack).
- `health`: `active`, `stalled`, `away`, `disconnected` (a kept slot: `keptUntil` is when it is freed; the entry's `id` is the old one).
- `rttMs` from the transport (`ITransport.RoundTripMs`, E29.b), `-1` unknown.

`GET /api/log?after=<seq>&limit=<n>` (default after 0, limit 200, at most 2000): `{ "lines": [ { "seq": 812, "time": "...",
"text": "room 1: player 3 kicked" } ], "next": 813 }`.

`GET /api/events`: Server-Sent Events. `event: snapshot` with `{ "status": …, "players": … }` when it changed, at most every 250 ms;
`event: log` with one line; a `: ping` comment every 15 s. The panel reads it with `fetch` streaming (EventSource cannot send the
`Authorization` header).

Errors: HTTP 400 `invalid` (bad JSON, field or value), 401 `token`, 404 `notFound` (no such player, kept slot or ban), 409 (not
allowed now: `kitClash`, `notPaused`, `noAllowlist`, else `refused` with the room's reason as the message), 421 `host`, 429
`attempts`, 503 `timeout` (the loop did not answer in 2 s). Body: `{ "error": "<code>", "message": "<English text>" }`; the panel
shows its own RU/EN text by code and falls back to the message. A refused action is logged as `admin: <METHOD> <path> refused:
<why>` (E29.f).

## 5. Endpoints

Every endpoint needs the token. Request bodies are JSON (an empty body is `{}`). Actions answer `200 { "ok": true }` (plus the
fields listed) or an error.

| Method, path | Body | Allowed (phase) | Effect | Card |
|---|---|---|---|---|
| `GET /api/status`, `/api/players`, `/api/log`, `/api/events` | | any | §4 | E29.e |
| `POST /api/players/{id}/kick` | `reason?` | any | `Reject(Kicked)`; in a match the AI plays the position (as a quit); the session is forgotten | E29.c |
| `POST /api/players/{id}/host` | | any | the player becomes the room's host (`Lobby.SetHost`) | E29.c |
| `POST /api/players/{id}/captain` | `side?` (0/1) | Room, Team select, Tactics, Result | captain of the player's side (E24 handover rules); in the Room a list player swaps with the captain of `side` (required for it) | E29.c |
| `POST /api/players/{id}/to-list` | | any | Room: back to the common list; other phases: gives up the number as a quit (AI plays) and stays connected as a spectator | E29.c |
| `POST /api/slots/{number}/free` | | Match, Result | a kept slot of a dropped player is freed (its reconnect token is forgotten) | E29.c |
| `PUT /api/room/settings` | settings fields of §4, any subset, including `replaySeconds` (0 for Last shot or 2–5 fixed seconds) and `replaySlowdown` (1–4) | Room | as the host's MenuEdit Settings: validated by `MatchConfig` (ranges there), LobbyState broadcast | E29.d |
| `POST /api/room/reset-draft` | | Room | every non-captain back to the list, turns from side 0 (as an agreed reset) | E29.d |
| `POST /api/room/force-start` | | Tactics | starts without the ready flags; a kit clash still refuses (409 `kitClash`) | E29.d |
| `POST /api/room/abort-match` | | Match | ends without a result (`Lobby.AbandonMatch`: Room, series kept) | E29.d |
| `POST /api/room/next-game` | `newSeries: bool` | Result | as the host's MenuEdit 6 (0 next game, 1 new series) | E29.d |
| `POST /api/room/release-pause` | | Match, paused | command ReleasePause | E29.d |
| `POST /api/room/end-break` | | Match, held break | command EndBreak (ends the break even if a team waits) | E29.d |
| `PUT /api/room` | `name?`, `locked?`, `maxPlayers?` (1-32) | any | name: LobbyState at once; locked: new players refused, reconnects with a kept token pass; maxPlayers: new handshakes (players above it stay); saved in admin-state.json | E29.d, E29.f |
| `POST /api/room/key` | `key` (text, 1-64 characters) | any | rewrites the key file; new handshakes need it; connected players stay. A player who drops needs the new key to reconnect (the panel says so) | E29.f |
| `GET /api/bans`, `POST /api/bans`, `DELETE /api/bans/{id}` | `kind` (`ip`/`name`), `value`, `minutes?`, `reason?` | any | §6; a new ban kicks matching connected players; answers `id` and `kicked` (player ids). A ban's id is its position in deny.txt (ids after a deleted one move down) | E29.f |
| `GET /api/allowlist`, `PUT /api/allowlist` | `{ "lines": [...] }` | any | GET: `{ enabled, lines }`. PUT: validated by `Allowlist.TryParse` before it is saved; applies to new connections; answers `notCovered` (connected player ids the new list does not cover; they stay). Without `--allow` 409 `noAllowlist` | E29.f |
| `DELETE /api/state` | | any | removes admin-state.json (§1) | E29.f |
| `POST /api/notice` | `text` (≤ 128 UTF-8 bytes) | any | ServerNotice to every peer (§9) | E29.i |
| `POST /api/shutdown` | `seconds` (0-600, default 60) | any | countdown notices at 60/30/10/5 s, then as SIGTERM (exit 0); `DELETE /api/shutdown` cancels | E29.i |
| `POST /api/room/restart` | `seconds` (0-600) | any | countdown, then the room closes (Leave(ServerShutdown)) and a fresh room opens on the port | E29.i |

Not in this epic: changing packs or mods (they are loaded at process start; restart the service), several rooms, chat, metrics.

## 6. Bans and admission

- A **handshake admission hook** in Game.Net (E29.d): `ServerHandshake.Admission(name, address) → null | CloseReason`, asked when
  Hello arrives. The dedicated server answers it from the lock flag, `maxPlayers`, the IP bans and the name bans. Hello carries
  no token (Reconnect follows the Welcome), so a locked room admits a name that has a dropped session with a kept number. A refused
  player gets `Reject(Banned)` (10, bans) or `Reject(Locked)` (11, lock) since protocol 7 (E29.i, §9).
- IP bans are also checked in the transport's accept callback next to the allowlist (no handshake at all; logged once a minute).
- Expired entries are dropped on load and once a minute; `deny.txt` keeps the rest.

## 7. CLI

`Kunio.Game.Server admin [--port n] [--token-file f] [--config server.conf] [--json] <command> [args]` (E29.j). Port and token file
default from `--config` (else `server.conf` in the current folder if present, else 7780 and `admin-token.txt`). The CLI talks to
`127.0.0.1` only.

| Command | Endpoint |
|---|---|
| `status`, `players`, `log [-f] [-n N]` | GET status / players / log (`-f` follows the events) |
| `kick <id\|name> [reason]`, `host <id\|name>`, `captain <id\|name>`, `to-list <id\|name>`, `free-slot <number>` | players, slots |
| `settings <key=value>...` (e.g. `halfSeconds=180 botSpeed=hard`), `reset-draft`, `force-start`, `abort`, `next-game [--new-series]`, `release-pause`, `end-break` | room |
| `name <text>`, `lock`, `unlock`, `max-players <n>`, `rotate-key [<key>\|--random]`, `reset-state` | room, key, state |
| `ban <ip\|cidr\|name> [--minutes n] [reason]`, `unban <id>`, `bans`, `allow list\|add <entry>\|remove <entry>` | bans, allowlist |
| `say <text>`, `shutdown [seconds]`, `shutdown --cancel`, `restart [seconds]` | notice, shutdown, restart |

A name argument that matches several players is an error listing their ids. `rotate-key --random` prints the new key once (the
operator gives it to the players). Output: short tables; `--json` prints the API's JSON. Exit codes: 0 ok, 1 refused by the server
(the message printed), 2 bad arguments, 3 server not reachable or 401.

## 8. Web panel

Embedded static files (E29.g/h), RU/EN switch, phase names in the game's terms (Комната, Выбор команд, Раздевалка, Матч, Итог):
- **Обзор**: the status header (§4 server and room), the match block (clock, score, pause/break), the players table, the live log
  with a text filter.
- **Игроки**: a menu per row (kick with a reason, ban, host, captain, to the list, free a kept slot).
- **Комната**: settings form (only in the Room; the same fields and limits as the game's match settings), reset draft, force start,
  abort, next game, release pause, end break; name, lock, max players.
- **Сервер**: key rotation, allowlist editor, bans list, notice, shutdown / restart with a countdown and cancel.

Destructive actions (kick, ban, abort, key rotation, shutdown, restart) ask for confirmation. A control not allowed in the current
phase is disabled with its reason as a tooltip.

## 9. Protocol changes (E29.i, protocol 7)

- **ServerNotice** (0x42, S→C, reliable): B kind (0 info, 1 shutdown in N s, 2 room restart in N s, 3 cancelled), U16 seconds,
  B length + text (UTF-8, ≤ 128 bytes; empty for the countdown kinds, whose text the client builds in its language). Sent to every
  authenticated peer, spectators included. The client shows a banner (info for 8 s; a countdown until it ends) over the lobby
  screens and the match, never over the score, without pausing.
- **CloseReason** 10 `Banned`, 11 `Locked` (the client's join screen shows them).

## 10. HTTP stack (measured 2026-12-16)

Self-contained single-file `linux-x64` builds of a minimal app (compression on, as the server's csproj), .NET 8.0.34:

| Stack | Size |
|---|---|
| `HttpListener` (System.Net, no new dependency) | 36.1 MB |
| ASP.NET Core minimal API (`WebApplication.CreateSlimBuilder`, Kestrel) | 47.8 MB (+11.8 MB) |

Choice: **ASP.NET Core (Kestrel)**: the supported server, streaming responses for SSE that work the same on Linux and Windows,
no URL-ACL issues on Windows (http.sys, which `HttpListener` uses there, refuses some prefixes to non-admin users), and request
limits and timeouts built in. The +12 MB per server build is acceptable for a VDS. `Microsoft.AspNetCore.App` is a framework
reference of the .NET SDK (no NuGet package to track). Kestrel limits: 64 KiB request body, 30 s headers timeout, at most 16
connections.
