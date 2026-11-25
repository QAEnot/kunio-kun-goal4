# E3.3.f notes

## Files
- `src/Game.Core/Start/ClassicStartBuilder.cs` (new): `Build(rom, options)`.
- `src/Game.Core/ClassicMatch.cs`: `NewMatch` builds the state with it.
- `tests/Game.Core.Tests/Start/StartBuilderTests.cs` (new); `StartCaptureTests.NewMatchMatchesCapturedStarts` now runs
  (options read from each capture; RNG = the state after power-on from the capture's power-on RAM);
  `ClassicMatchOptionsTests` (the zero seed is rejected for the reason below).

## How the state is built (profile of E3.3.e.2)
1. Power-on RAM all zeros — the AllZeros state of the reference captures (only 35 untouched zero-page bytes keep it;
   the match does not read them), `ClassicPowerOn.Run`.
2. RNG $45/$46 := `options.Seed` (the state after 07:FE0B). The ROM ORs $25 into both bytes, so seeds without those
   bits are rejected (not reachable from any power-on RAM). Zero power-on RAM gives $2525.
3. A menu route generated from the options, run natively with `ClassicHeadlessHost` to the first step with
   $58 = $59 = 0 (one press, then one released step, as start_scenarios.lua):
   - title: Start until screen 2;
   - family $80 (menu 1 entry 0): A, A, Start (password state) → sub E → sub 2: team 1 by the cursor (05:89F9) → A →
     sub 3 Start → sub 4 A until the match. Mode $81 only, one player, team 0 = 0, environment from the ROM (BB47);
   - families $40/$20 (entries 1/2): down to the entry, A; side until $5D = players (05:863A/8698: entry 1 gives 2..4
     players, entry 2 gives 1..2); difficulty cursor 0..2 (05:86A0), A → sub 5: team cursors (05:8CFE; one pad when
     $57 bit 5 and one player, 05:8B80) → sub 6: rows set to the environment (right until the value, down while a
     later row differs as 05:955D reads it, then Start), or Start at once without an environment; family $40 then
     sub 3 Start and sub 4 A (both pads with two or more players) until the match.
   - Cursor moves: right four times then down, repeated (a menu grid is at most four wide).
4. The result is checked (teams, mode, players, environment rows); a mismatch, an unreachable cursor or 20000 steps
   without the match throw `NotSupportedException` with the screen/state.

## Tests
- `NewMatchMatchesCapturedStarts`: default, other-teams, rain (with environment), two-humans — 0 differing bytes
  outside the NMI domain and the presentation bytes (E3.3.e.2) against the Mesen captures.
- `UnsupportedOptionsAreRejected`: 10 cases, each with its reason.
- `OptionsAreAppliedAndTheMatchRuns`: all 12 family-$80 opponents and 40 random family $40/$20 option sets
  (teams, players, difficulty, environments): all 52 built with their options; 300 match steps from each.
- Full solution: Core 490 passed / 5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Unsupported (with reasons in the exceptions)
- Menu family $10 (menu 1 entry 3 is not reachable with the pad), family $80 with other modes / teams / players or
  an environment, teams outside the menus' tables, difficulty 3, seeds without the $25 bits.
- Power-on RAM other than zeros is not an input (only the 35 unread zero-page bytes would change).
