# E5.q notes: break vote and everybody gone

## Files
- `src/Game.Net/Server/ServerCore.cs`: BreakVote requests (`_votes`, reset per break), `Waits(team)`/`TeamWaits`, the held break
  ends only when no team waits (the limit included); everybody-gone hold and 5-minute end (`EverybodyGone`, `Close`, `Closed`,
  `RoomClosed`); joiners after the close get Leave(ServerShutdown).
- Outside the card's scope, needed: `Messages` `CommandId.BreakVote = 5` (Command id range); `Simulation/MatchCommands`
  `BreakVote(bool)` and its argument check; `Lobby.AbandonMatch()` (phase Room, no result).
- Tests: `tests/Game.Net.Tests/Server/BreakVoteTests.cs` (7, no ROM); the `ServerCoreTests` harness made internal for reuse, its
  `FakeMatch.SaveState` snapshot-sized (State messages on reconnect); codec tests: command id 5 valid, 6 invalid.
- Docs: NETPLAY §8 command table (5), §10 implementation paragraph.

## Decisions
- **Absent / present.** Absent = stalled, away, or disconnected with the slot kept; a human who quit, or whose 5 minutes ended, is
  no longer waited for. Present = holds its number and is active; only present humans vote, only their votes count.
- **Majority** = strictly more than half of the present humans vote "go on"; a tie, no votes, or nobody present means wait. Votes
  are reset at each break and may change.
- **The wait and the captains.** The break ends when the captains are ready (or the limit passed) and no team waits. A "go on"
  majority does not end the break by itself: the line-up is still the captain's call.
- **Everybody gone holds the match** (no steps, not played by the AI): "keeps the match state" read literally; a return re-bases the
  step clock as after a break. The end: phase Room (no result in the series), Leave(ServerShutdown) to spectators, `RoomClosed`
  for the host (E5.l stops the process; the in-client host returns to its menu).
- A match without humans (AI only) never counts as "everybody gone".

## Verification
- `FullyQualifiedName~BreakVote|FullyQualifiedName~EverybodyGone`: 7/7 (about 1 s):
  majority go-on ends the wait (1 of 2 present is not enough, 2 of 2 is); a tie waits, a changed vote ends it; votes of the other
  team and a bad argument do not count; with `BreakLimitMs` 500 the waiting team holds 3 s past it, after "go on" the limit
  ends the break; the wait of a team with nobody present ends when the slot is freed after 5 minutes; everybody gone: held for
  5 minutes, then no match, phase Room, no result, `Closed`, the spectator gets Leave(ServerShutdown); one human back after 60 s:
  the match goes on, and still after the other's slot ended.
- Whole `Game.Net.Tests`: 140/140, about 6 s.

## Open questions
- Clients do not see the votes or which team waits (no message carries them). E5.m could show it from a LobbyState extension
  or a new message; to decide with the UI.

## Handoff
- E5.l: subscribe to `ServerCore.RoomClosed` (exit, or reopen a fresh room). E5.m: a "wait / go on" choice in the held break for
  teams with absent humans (CommandRequest BreakVote).
