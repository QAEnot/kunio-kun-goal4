# E30.l notes: the waiting screen where players wait

## Files
- New `godot/Scripts/Net/NetWaiting.cs` (+ `.cs.uid`): `Kind` (None, Teams, Locker, Start, Mods) and `Of(client, downloading)`: who
  only waits; `Figures` (left = the host team, right = the other, in the lobby's kits, `TeamChoice.SetNet` for mod art), `View`,
  `Fill` (message, progress, room lines each frame), `Info` (header «room: phase», each side's humans under its figures, captain
  first with «*»), `AllReady`, `ComputerSide`, `NameOf`.
- `godot/Scripts/Net/LobbyScreen.cs`: `Overlay.Wait` before the phase screens (after the update offer / download of E30.h); made
  again when the kind or the figures change; `ReadyInTeamSelect` (a non-captain was readied by `NetTeamSelectView`, which it no
  longer sees; retry `NetWishes.Retry` ms or a new LobbyState); `NetWishes` keeps ticking (unchanged: the lobby ticks it). The
  E30.h download progress line is set only on `Overlay.Download` now (it overwrote any waiting view).
- `godot/Scripts/Net/NetMatchRunner.cs`: the held break: `BreakScreen.Wait` = the waiting screen with `BreakWait.Info` and a
  Выйти из комнаты button top left; `BreakScreen.Vote` = the old info screen (`BreakWait.Fill`) while this client has a vote.
- `godot/Scripts/Net/BreakWait.cs`: `Votes(client)`, `Info(client, text, half)`.
- `godot/Scripts/Net/NetSmoke.cs`: `ShowWaiting` ("three"'s waiting view, hidden under the lobby), `WaitingFrames`, `waiting=ok N`
  in the line (fails at 0), `e30l-waiting.png`.
- `data/text/ru.json`, `en.json`: `net.mods.downloading` («Загрузка модов комнаты» / "Downloading the room's mods").
  `wait.locker` / `wait.progress` were already there (E30.h).

## Who waits (as built)
- Team select: not a captain (player without captaincy, list player, spectator), except the host while a side has no humans (it
  steers that side's team, E20.l: it keeps the team select screen).
- Tactics: not a captain → Locker («Команды в раздевалках…»); every human ready, no kit clash → Start («Матч вот-вот начнётся») for
  everybody but a host captain (a captain who is ready but not everyone is keeps the locker room: «Готов, ждём остальных», can still
  go back to Тактика).
- Mod download (E7.w `NetSession.Download`): anybody, any phase, with `Progress = (Received, Total)` and the mods message; no room
  lines. The update offer/download (E30.h) still comes first.
- Held break: a non-captain, a spectator and a ready captain wait on the waiting screen («Перерыв», «Nй тайм» above; each side's
  captain with «готов» / «в раздевалке» under its figures). **Placement choice:** the vote (BreakWait, E25.r) needs a menu with
  actions; it is shown instead of the waiting screen only while this client has a vote to cast (a human, somebody absent), so the
  vote and the absent list never share the canvas with the sprites. Leave stays: a Godot button top left on the waiting screen (the
  status line is bottom left, «Зритель» top right), the vote screen's own action, and Esc → settings → Покинуть комнату.
- Captains keep team select and the locker room (and the break's locker room until ready).

## Confirmed
- Real path (Godot headless, LiteNetLib loopback, classic pack, 4 players + watcher): `waiting=ok 40` and 38 in a second run ("three", no captain: 40
  frames of its waiting view), the rest of the line unchanged (`hashes-equal checked=7 … draft=ok … fill=ok 235/0 settings=ok 3 min
  mod-team=ok … spectator=ok 5`).
- Picture `e30l-waiting.png` (Tactics, looked at): «SMOKE: тактика» on top, the message centred in 2 lines above the sprites, coach and
  captain left and mirrored right, the ball between them, «ONE * / THREE» and «TWO * / FOUR» under the figures; nothing overlaps.

## Hypotheses / not verified
- The held break's waiting screen and the vote switch are not run by any smoke (the netplay smoke has no held break); the code path
  builds (same view and Info drawing as above).
- The mod download view is not run (the smoke shares its content, no download happens); `Received/Total` is in bytes, drawn in MB.
- In the smoke the waiting view is "three"'s, built by the same `NetWaiting` calls, but hidden under the own captain's screen (the own
  client is the host captain); the own lobby's `Overlay.Wait` path is the same code with `_client`.
- Wait for the start is usually a few frames (the host starts at once when everyone is ready); it shows longer only if the host
  is slow or not a captain.

## Tests
- `python scripts/task.py test Game.Presentation.Tests "WaitingScreen"`: 12/12. `Game.Content.Tests "Text|Strings"`: 9/9.
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors.
- Godot headless `--smoke-pack artifacts/packs/classic --smoke-netplay` with KUNIO_SCREENSHOTS: exit 0, `waiting=ok 40`.

## Handoff
- **E30.k (smoke):** a held break in the netplay smoke (a dropped human) would cover `BreakScreen.Wait` / `Vote`; a room with a mod
  the own client lacks would cover the mod download view (`net.mods.downloading` + progress).
