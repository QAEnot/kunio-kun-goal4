# E29.j notes

`src/Game.Server/AdminCli.cs`, `Program.cs` (`admin` subcommand + usage line). Every command of docs/ADMIN.md §7; port and token
file from `--config` (else `./server.conf` if present, else 7780 and `admin-token.txt`); 127.0.0.1 only; `--json` prints the
API's JSON. Names resolve through `GET /api/players` (exact, then ignoring case; several → exit 2 with the ids). `ban` picks
`ip` for an address or anything with `/`, else `name`. `allow add|remove` reads the list and PUTs it back. `rotate-key --random`
prints the new room key once; the admin token is never printed. `log -f` follows `/api/events` (skips lines already shown).
Exit codes: 0 ok, 1 refused (HTTP ≥ 300: `<status> <code>: <message>`), 2 bad arguments, 3 unreachable / 401 / 429 / no token file.

Tests: `Game.Server.Tests "AdminCli"` 3/3 (status, players, --json, kick by name, refused 404/409/400 → 1, bad arguments → 2,
say, reset-draft, shutdown + status + cancel, log -n; wrong token / closed port / missing token file → 3; port from server.conf).

Example session (against the opt-in AdminWebDemo host, `--port 7790 --token-file …`):

```
$ admin status
server  0.9.0, protocol 6, UDP 7777, up 0m 0s, content 
room    1 'Admin test', room, players 3/32 (numbers 0, spectators 0, kept 0)
(exit 0)
$ admin players
 id  name             address         no  role      health       rtt
  1  Вася             10.0.0.1         -  list      active       0 ms host
  2  Петя             10.0.0.2         -  list      active       0 ms
  3  Коля             10.0.0.3         -  list      active       0 ms
(exit 0)
$ admin kick Коля флуд
ok
(exit 0)
$ admin ban 10.0.0.0/24 --minutes 30 спам
ban 1 (ip 10.0.0.0/24); kicked: 1, 2
(exit 0)
$ admin bans
  1  ip   10.0.0.0/24          until 2026-12-16T17:48:34.427Z спам
(exit 0)
$ admin allow add 192.168.0.0/16
ok
(exit 0)
$ admin say Рестарт в 20:00
ok
(exit 0)
$ admin shutdown 300
ok
(exit 0)
$ admin status
server  0.9.0, protocol 6, UDP 7777, up 0m 0s, content , shutdown at 2026-12-16T17:23:35.158Z
room    1 'Admin test', room, players 0/32 (numbers 0, spectators 0, kept 0)
(exit 0)
$ admin shutdown --cancel
ok
(exit 0)
$ admin lock
ok
(exit 0)
$ admin abort
admin: 409 refused: no match
(exit 1)
$ admin log -n 6
17:18:34  room 1: admin: kick 2 (banned)
17:18:34  room 1: notice: Рестарт в 20:00
17:18:35  room 1: notice: shutdown 300 s
17:18:35  room 1: notice: cancelled 0 s
17:18:35  room 1: admin: lock the room
17:18:35  admin: POST /api/room/abort-match refused: no match
(exit 0)
```
