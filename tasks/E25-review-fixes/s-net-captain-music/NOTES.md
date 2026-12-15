# E25.s notes

## Rule (developer 2026-12-15)
Both captains chose: one of the two at random; one chose: that one; none: the field's default.

## Changed
- Protocol 6: MenuEdit 7 Music (B config team, B tune 1-127; Tactics or a held break; that side's captain), LobbyState ends with
  the two tunes; CommandId 6 Music (server only; B tune).
- `Lobby`: `_music` by config team, `TakeMusic(pick)` decides only when a choice is new since the last call (so a second half
  keeps the tune unless a captain chose again); entering Tactics clears the choices.
- `ServerCore`: at the match start (before step 0) and before EndBreak it enqueues Music(tune) when `TakeMusic` gives one; the
  random pick uses the server's random source; every peer gets the decided tune in Confirmed (replays too).
- `ClassicNetMatch.Apply(Music)`: `$055A` through SaveState/LoadState (the snapshot starts with the 2 KiB RAM; Game.Core has no
  single-byte edit and is outside this card's scope). Offline writes the same byte into the start state / EndBreak's edit
  (`LockerRoomView`), and the kickoff plays it.
- Client: the locker room's Музыка for captains (Tactics phase and break) opens `NetMusicView` (`MusicScreen`, the cursor's tune
  plays, Рандом picks locally); the choice goes out through `NetWishes.Music`. The locker room plays the own side's tune once chosen.

## Tests
- `Game.Net.Tests` "LobbyTests|MessageCodec|ServerCoreTests|ClassicNetMatchTests|BreakVote": 104/104. New:
  `TheCaptainsTunesGiveTheMatchsMusic` (rule), `TheCaptainsTunesGoInBeforeStepZeroAndBeforeTheBreaksEnd` (Music at step 0, Music
  then EndBreak at the break, a client's Music refused), `TheMusicCommandSetsTheTune` (only `$055A` changes). Codec: sizes and the
  range checks moved by the two bytes, menu edit 8 and command 7 rejected, tune 128 rejected.
- Client builds; smoke by `finish`. Not heard in a real network game yet.

## Hypotheses / open
- T358 tunes (≥ $51) need the T358 sound image; a peer without it requests an id the original driver does not know (the match
  stays in step: RAM only; its sound may be silent or wrong). The menu offers them only when the local client has the image.
