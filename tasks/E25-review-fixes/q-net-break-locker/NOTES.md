# E25.q notes

## Changed
- `src/Game.Net/Lobby/Lobby.cs`: `BreakOpen` clears the ready flags when the break opens or closes; `MarkBreakReady(number)` sets a
  slot's Ready while the break is open. `ServerCore` calls it on a captain's CommandRequest EndBreak, so LobbyState carries the
  captains' break readiness to every client (no protocol change).
- `godot/Scripts/Net/NetWishes.cs`: `Tick(inBreak)`: in a held break (stage Match) a captain's line-up wish goes out as MenuEdit 5,
  ready as CommandRequest EndBreak (retried every 400 ms or new LobbyState until the slot shows Ready); no kit, no un-ready; a
  non-captain is not made ready.
- `godot/Scripts/Net/NetLockerView.cs`: `Half`, `InBreak`: in a break only Тактика and В игру (Форма and the kit-clash refusal are
  the pre-match locker room's), Тактика removed once the slot is Ready.
- `godot/Scripts/Net/NetMatchRunner.cs`: while `InHeldBreak` the locker room (half `$0559` + 1 of the session's match, as offline
  `MatchRunner.HoldBreak`) or its Тактика (`NetTacticsView`) covers the match; when the break ends they go, the menu tune stops and
  held pads are ignored. The Godot panel keeps only the vote buttons (E25.r restyles them); its Ready button and texts are gone
  (strings `net.break*` removed).

## Tests
- `Game.Net.Tests` "HeldBreak|BreakVote": 12/12; `HeldBreakWaitsForTheCaptainsThenEndsWithTheirLineups` now checks the captain's
  slot Ready after its EndBreak and cleared after the break.
- Client builds (0 warnings). Not seen on screen: the net smoke does not reach half time (minimum half 1 min); the developer's
  two-client test is the check.

## Hypotheses / open
- The waiting part (who is ready, absent players, votes, leave) is E25.r; the music item is E25.s.
