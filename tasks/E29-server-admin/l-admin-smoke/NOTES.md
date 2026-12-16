# E29.l notes

`tests/Game.Server.Tests/Admin/AdminSmokeTests.cs` (`[SkippableFact]`, skipped without `research/roms/…nes`; csproj gets
Xunit.SkippableFact): builds the classic pack from the ROM into a temp folder (outside the repository, deleted after), writes
`server.conf` (free UDP and TCP ports, `admin-port`), runs the real `HostCommand.Execute` on a thread, connects two `NetClient`
bots over LiteNet UDP (alpha first so it is host and number 1) with `LobbyPilot`s, and drives everything through `AdminCli`:

1. match running (> 60 confirmed steps) → `status --json` (phase match, name Smoke), `players` lists both;
2. `say смоук` → both bots get ServerNotice Info;
3. `kick beta smoke` → beta closes with **Leave(Kicked)** (after the handshake the server sends Leave, not Reject — docs/ADMIN.md §5
   says `Reject(Kicked)`: wording to fix there), beta gone from `players`, alpha's match runs on 60+ steps (AI on number 2);
4. `settings halfSeconds=180` refused in the match (exit 1), `abort` → Room, then accepted (alpha's LobbyState shows 180);
5. `shutdown 5` → alpha gets Shutdown 5, then Leave(ServerShutdown); host exits 0 with `stopping (admin shutdown)`; `status`
   afterwards exits 3.

Run: `python scripts/task.py test Game.Server.Tests "AdminSmoke"` — passed, 18 s (under the 60 s limit). Side note: on the stop,
ServerCore logs "closed; a new room opens" (its RoomClosed text) although the process stops right after — cosmetic.

Output:

```
 $ admin --json status  → 0
 $ admin players  → 0
 id  name             address         no  role      health       rtt
   1  alpha            127.0.0.1        1  player    active       0 ms host captain
   2  beta             127.0.0.1        2  player    active       0 ms captain
 $ admin say смоук  → 0
ok
 $ admin kick beta smoke  → 0
ok
 $ admin --json players  → 0
[{"id":1,"name":"alpha","address":"127.0.0.1","joinedAt":"2026-12-16T17:27:01.142Z","number":1,"side":0,"position":0,"captain":true,"host":true,"role":"player","health":"active","waitingToJoin":false,"rttMs":0,"packMatches":true,"keptUntil":null}]
 $ admin settings halfSeconds=180  → 1
admin: 409 refused: settings are edited in the room
 $ admin abort  → 0
ok
 $ admin settings halfSeconds=180  → 0
ok
 $ admin shutdown 5  → 0
ok
 $ admin status  → 3
admin: the server is not reachable on 127.0.0.1:1066: Подключение не установлено, т.к. конечный компьютер отверг запрос на подключение. (127.0.0.1:1066)
 total 17080 ms
 2026-12-16 17:27:00.934Z no allowlist: every address may try the room key
 2026-12-16 17:27:00.948Z content: classic@1.0.0, gameplay hash e65c45192a714cf3...
 2026-12-16 17:27:00.948Z kits: no T358 sprite image in the packs: picks go out as the captains chose, no clash test
 2026-12-16 17:27:00.950Z admin token created in C:\Users\Enot\AppData\Local\Temp\kunio-admin-smoke-hntgrnro.ope\admin-token.txt
 2026-12-16 17:27:00.959Z listening on UDP 61059, game 0.1.1, protocol 7, at most 32 players
 2026-12-16 17:27:00.983Z room 1 'Smoke' open
 2026-12-16 17:27:01.064Z admin API on http://127.0.0.1:1066/ (token in C:\Users\Enot\AppData\Local\Temp\kunio-admin-smoke-hntgrnro.ope\admin-token.txt)
 2026-12-16 17:27:01.143Z room 1: player 1 (alpha) joined
 2026-12-16 17:27:01.195Z room 1: player 2 (beta) joined
 2026-12-16 17:27:01.230Z room 1: player 1: LobbyRequest refused: pick a team first
 2026-12-16 17:27:01.341Z room 1: match started, seed 24641, start hash A74199274C7A03CC
 2026-12-16 17:27:01.342Z room 1: match started: seed 6041, hash A74199274C7A03CC, step 0 at 3387 ms
 2026-12-16 17:27:01.345Z room 1: player 1: LobbyRequest refused: not in tactics
 2026-12-16 17:27:07.518Z room 1: notice: смоук
 2026-12-16 17:27:07.545Z room 1: player 2 kicked
 2026-12-16 17:27:07.546Z room 1: admin: kick 2 (smoke)
 2026-12-16 17:27:07.547Z room 1: human 2: Disconnected
 2026-12-16 17:27:10.584Z admin: PUT /api/room/settings refused: settings are edited in the room
 2026-12-16 17:27:10.589Z room 1: admin: abort the match
 2026-12-16 17:27:10.612Z room 1: admin: settings
 2026-12-16 17:27:10.628Z room 1: notice: shutdown 5 s
 2026-12-16 17:27:15.628Z room 1: server shutting down
 2026-12-16 17:27:15.628Z room 1: closed; a new room opens
 2026-12-16 17:27:15.642Z room 1: player 1 left: RemoteConnectionClose
 2026-12-16 17:27:15.691Z stopped
```
