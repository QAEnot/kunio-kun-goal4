# E30.j NOTES: the info spectator (RoomInfo, the waiting screen)

## Files
- New `src/Game.Net/Messages/RoomInfoRecord.cs`: `RoomInfoRecord` (typed fields 1-11 over the frozen `RoomInfo`, `Unknown` keeps
  the other ids, `Read` throws `FormatException` on a known field with a wrong length or a body that does not parse exactly, `Fit`
  cuts a string to an S), `RoomInfoPlayer` (side 0/1, 255 list, 254 spectator; flags captain/host/dropped/plays), `WaitingReason`.
  The `RoomInfo` message itself is unchanged (MessageCodecTests feed it random tails).
- New `src/Game.Net/Server/RoomInfoFeed.cs`: per floor-only peer: the record at once on joining, then each peer checked at most once
  every 1000 ms and sent only a changed record; builds nothing without floor-only peers. `ClassicTeamNames` (English, en.json).
- `src/Game.Net/Server/ServerCore.cs`: `RoomInfoNow()` (from the lobby, `Match.Clock`, the sessions, `_floor`), `RoomInfoSent`,
  the feed pumped at the end of `Tick` (not after Close), floor peers added/removed, `_finalClock` (the result's score);
  LobbyRequest 11 refused ("the spectators are full") when lobby spectators + floor-only peers reach `MaxSpectators` (E30.g's gap).
- `src/Game.Net/Server/ServerOptions.cs`: `TeamName` (registry number → name, for mod teams; null → classic English name of the look).
- `godot/Scripts/Net/InfoSpectator.cs` (+ `.cs.uid`): RoomInfo → message, header, two name columns, footer.
- `godot/Scripts/Net/NetSession.cs`: `RoomInfo` (parsed from `Other`, malformed logged and ignored, cleared on Leave).
- `godot/Scripts/Net/LobbyScreen.cs`: `Overlay.Watch`: with no LobbyState and a non-optional offer (floor-only) the waiting screen
  replaces the info screen, refreshed on each new record; Выйти из комнаты and «Обновление до X» (when the offer is hidden) in the corner.
- `godot/Scripts/Ui/Screens/WaitingScreen.cs`, `WaitingView.cs`: `WaitingInfo` (header / left / right / footer lines, cut to fit,
  left out when they would reach the message or the sprites); `Message` and `Info` settable live.
- `data/text/ru.json`, `en.json`: `net.info.draft/start/match/result/people`.
- `docs/UPDATES.md` §5: "As built (E30.j)" (values of every field, new field 11, when each field is sent).
- Tests: new `tests/Game.Net.Tests/Server/RoomInfoTests.cs` (9); `FakeMatch.Clock` settable; UpdateTransferTests' floor `Peer`,
  `Pump`, `Join`, `Floor` made internal.

## Confirmed (tests)
- Every field round-trips through MessageCodec (Cyrillic names, overtime half 3, 255 team); an empty record is 3 bytes.
- A later record (version 9, fields 12 and 200 among known ones) reads the known fields, keeps 12/200 in `Unknown`, writes back
  byte-identical.
- Nine malformed known fields (wrong fixed lengths, S cut short, trailing bytes, player count too high) throw; the frozen message
  still decodes.
- From a lobby: name, phase Room, game version, spectators 2 (one lobby spectator + the floor peer), no teams/score/clock, host flag,
  spectator side 254; the floor peer is not listed; after Ready × 2: TeamSelect, waiting 1, both captains flagged. Players and
  spectators of the lobby get no RoomInfo.
- From a match: phase Match, waiting Start before step 0, then None; teams 3/5 with names, score/clock/half from `Match.Clock`
  and their change; a match without a clock leaves 5/6/7 out. Host-given team name used.
- Rate: an unchanged room sends nothing for 3 s; 5 changes 300 ms apart → 1-3 sends, ≥ 1000 ms apart, the last state arrives.
- In a running match (Confirmed/State flowing) the floor peer gets only frozen-floor types (RoomInfo ≥ 3 times, ServerNotice).
- MaxSpectators 1 with one floor peer: LobbyRequest 11 refused, the player stays in the list.

## Hypotheses / not verified
- The client's waiting screen with the info was not screenshotted or tried against a server of another protocol (all builds are
  protocol 8 / simulation 1). Space at 256 × 224: header ≤ 3 lines above the message; under the figures about 5 names per side before
  the 2 footer lines (a 6th name of a full side may be left out).
- The figures are the client's own config's teams (RoomInfo has no line-ups); the room's teams could be drawn from field 11 later.
- Mod team names: without `ServerOptions.TeamName` (not set by Game.Server nor the listen server yet) field 4 carries the look's
  classic English name; the client localizes only classic numbers (field 11 < 14).
- Draft side of a player during a match is taken from `LobbyDraft.Place` (as AdminSnapshot); dropped players show side 255 if the
  draft no longer places them.

## Tests
- `python scripts/task.py test Game.Net.Tests "RoomInfo"`: 9/9.
- `Game.Net.Tests "RoomInfo|UpdateTransfer|Spectator|FrozenFloor|MessageCodec"`: 107/107. `Game.Content.Tests "Text|Strings"`: 9/9.
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors. Godot `--headless --import`: `InfoSpectator.cs.uid`.

## Handoff
- **E30.k (smoke):** run a server with another `SimulationVersion` (or a client built with `Hello.CurrentProtocol` 9) and check: the
  offer, «Смотреть без обновления» → the waiting screen with the room's name, teams/score/half/clock in a match, the names under
  the figures, the footer; RoomInfo ≤ 1/s in the server log (`RoomInfoSent`). Screenshot the Watch overlay.
- Game.Server / NetSession may set `ServerOptions.TeamName` from the content's `TeamRegistry` (mod team names).
