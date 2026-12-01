# E13.b notes

## Files
- `src/Game.Core/Flow/MatchStarter.cs`: `MatchStarter.Start(config, rom, seed)` -> `MatchStart` (RAM of the first match step, human number of
  each engine pad); `SetClock`.
- `tests/Game.Core.Tests/Flow/MatchStarterTests.cs`.
- `src/Game.Core/ClassicTargetGeometry.cs` (bug found on the way, see below), `tests/Game.Core.Tests/ClassicAiTests.cs` (its ROM test).

## Confirmed
- Same choices through the original menus (`ClassicMatch.NewMatch`, family $40, teams 0/11/9/13/7, 2 or 4 pads, all weather rows, humidity 0/20/80/100):
  60 starts x 3000 steps of random pads (no Start/Select) equal in objects, options, line-up, clock, conditions, weather and control bytes.
  Taken over from the menu run: RNG state and what the setup draws from it ($0603, $05F1, $05D5+), the frame counter $0300, $D9 (blinking
  cursor). Not compared: sprite placement $03AD-$03E7, scratch, sound, stack.
- Bytes the kickoff does not reset and the match reads: $DA and $DC (menu figures "visible") and $0496 (last direction of object 0, always
  $40 after the menus). Found by bisection over the differing bytes.
- T358 matches run with $57 = $42, family $40 with difficulty 2 (dumps of E12.b); the AI and shots read bits 0-1. Used here.
- T358 field bytes $05F3, $05F4 for the three surfaces equal ours; $05F2 (a picture bank) is T358's own numbering. Rosters and roles equal.
- Wind direction $0495 bits 0-1 (03:BBB2): 0 = always one side, 2 = always the other, 1 = random. MatchConfig uses 1.
- Sand stays dry for any humidity (BB84). 05:BB84 sets 2:00 for every half: the owner of the half-time transition must call `SetClock`.
- **Crash fixed**: with no free outfield player 03:A59B passes a stale list entry (any byte) to 07:F691; Core threw
  `ArgumentOutOfRangeException` from a match of four random pads. 12000 ROM calls of that case match; the test fails on the old check.

## Rejected (NotSupportedException)
CPU against CPU, more than two humans a team, a left team with fewer humans than the right (E6: the pad tables are 0, 1, $0A, $0B); bot speed
(T358's $070B); penalty modes (E13.e); any line-up but the default (E12.e).

## Assumptions / hypotheses
- `MatchConfig` team id = engine roster id, provisional (E13.c, E13.g). All 14 ids play 1500 steps.
- Default formation F212 = engine formation 0 (E12.e). A CPU team (bit 7) loads its own formation and tactics from 05:BD18, as in the original.
- Tactics of a human team are the original's $55; T358 has $95 at the same point (its menu default, not studied).
- $0529 (region: music) = 0, not a setting of the new menus.
- Not done: the host/side mapping against T358 ($0700 assumed there). Clock of 10:00 is the byte 10; the HUD shows one digit for minutes (E15/E16).

## Tests
Full run: Core 561, Presentation 155, Oracle 87, Content 39, Audio 51 passed, 0 failed (skipped 5, 5, 1, 0, 0).
