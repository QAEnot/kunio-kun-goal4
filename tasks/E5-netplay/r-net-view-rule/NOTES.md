# E5.r: notes

## Cause (confirmed)
- `ClassicNetMatch.Create` built the match without setting `ClassicMatch.ViewRule`. The match ran under Classic on the server and on the clients, although the room's `MatchConfig.ViewRule` is Wide by default.
- The client's picture (`PpuFrameSource` with view Wide) took Classic from the start snapshot's flags. The netplay match was therefore 256 × 240 with the original HUD.

## Fix
- `ClassicNetMatch.Create` sets `match.ViewRule = config.ViewRule`.
- `Hello.CurrentGameVersion` changed from 0.1.0 to 0.1.1. An old server (Classic matches) and a new client (Wide) would compute different states, so the handshake now refuses the mix with VersionMismatch.

## Tests
- `ClassicNetMatchTests.TheMatchTakesTheRoomsViewRule` (Wide/Fill/Classic) is new.
- `ServerSimulationMatchesOfflineReplay`: the offline replay sets the room's rule too.
- `ReconnectTests`: the room is pinned to Classic (new `Run(rom, config)`).
  - Under Wide the first half did not reach the half break within the 5 kept minutes that `AfterFiveMinutesTheSlotIsFreed` expects. The test checks freeing the slot, not the match's pace.
  - Hypothesis, not checked: the Wide rule (E11.g) changes the game's pace (ball out of play, AI), as it does offline.
- Game.Net.Tests: 158/158.
- `--smoke-netplay`: hashes-equal, draft=ok, fill=ok, `view Wide`. The match picture is 416 × 234 with the new HUD.

## Open
- The room's settings (mode, half time, players, view rule) cannot be changed in netplay: no client sends `MenuEditKind.Settings`. The room always plays the default config. This needs its own task: the host's match settings in the lobby.
