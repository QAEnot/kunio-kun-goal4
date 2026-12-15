# E25.v notes

## Developer's report (2026-12-15)
Dedicated server 147.45.108.34: after a match everybody left; the next day the developer joined the same room: the name was grey,
did not take the free captaincy, could not be picked.

## Cause (from the code, not reproduced)
- Grey in the draft = `PlayerEntry.Matches` false = the gameplay hash in PeerInfo is not the room's (`Lobby.Matches`). Such a player
  stays in the list: `Draft()` takes only matching players as captains and a captain cannot place them. The hash = the base pack's
  PRG/CHR plus mod teams (`ContentPack.GameplayHash`); the room's is the server's pack at its start. So on the second day the
  client's pack (or mods) and the server's differed; which one changed is unknown (no log: see below).
- The only hint was one line on the room info screen.
- The developer's `godot.log` files were all smoke runs: Godot keeps 5 logs and every `task.py finish` smoke wrote one into the
  developer's user folder.
- Seen on the way: a room whose players all left at the Result stayed there (the next day the host had to press "next game").
- A client booted from the ROM has `Content == null`: `GameplayHashText` is empty and PeerInfo (32 bytes) would throw.

## Changes
- `DraftScreen`: `WatchReason`, `OwnWatching`; status "Вы зритель: другой пак игры" (red) and the hint "пак XXXXXXXX, комната
  YYYYYYYY" for the own player; a captain's cursor on a grey player shows "<name>: другой пак, не играет" instead of the key hint.
  `NetDraftView.WatchReason` builds the hint.
- `LobbyScreen` info: `net.hash_mismatch` with both hashes (16 digits).
- `JoinScreen`: join, host and reconnect refused without a content pack (`net.needs_pack`).
- `Lobby.Leave`: the last player leaving at the Result → `EmptiedAtResult` (new series, Room, no captains, draft reset, kits reset).
  Test `LobbyTests.AnEmptiedResultGoesBackToTheDraftWithANewSeries`.
- `ServerCore`: a PeerInfo whose hash differs is logged with both hashes (8 bytes) and the pack list (the dedicated server's log).
- `scripts/Test-GodotClient.ps1`: `--log-file` to `%TEMP%\kunio-godot-smoke.log` for the import and the smoke.
- NETPLAY.md §5.

## Tests
`task.py test Game.Net.Tests "LobbyTests|ServerCoreTests"`: 45 passed. Client build ok. The draft's new lines were not seen on
screen (no two-pack net smoke).

## Open
- Which side's pack changed on the developer's second day: compare the hash on the boot screen with the room's (now on the draft).
