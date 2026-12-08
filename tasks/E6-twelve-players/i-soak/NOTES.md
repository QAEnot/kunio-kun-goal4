# E6.i notes

## Files
- `tests/Game.Core.Tests/Flow/TwelveSoakTests.cs` (new): `MatchesRunToTheEndDeterministically` (6v6, 4v2, 1v3, 6 seeds each) and
  `ClassicControl` (the same counts for the classic 2 v 2).
- `research/notes/TWELVE_PLAYERS.md` §5: the numbers.

## Input
- Each human holds a direction (or none) for 4-30 steps; A and B 1/12 each per step; no Start/Select.
- Shootout: the kicker's human runs right 10 steps and shoots B down-right, or 20 steps and B up-right (a probe of 30 patterns in a
  6 v 6 tournament: these two scored 11 of 16 and 18 of 21; random input scores almost never, E6.f); the defending keeper's human
  stands (a randomly moving human keeper saved every kick of 195).
- Even seeds keep the score level in play (goals taken back), so overtime and the shootout are reached.
- Line-ups: 6v6 (all humans), 4v2 (side 0 humans on positions 1-4, side 1 on 2-3), 1v3 (side 0 position 3; side 1 positions 1, 2, 4).
  Human numbers: side 0 odd, side 1 even (`TeamLineup.Check`).

## Confirmed
- 18/18 matches over, no stall (no sub-screen held 3000 steps) and no exception: 6v6 48341 steps, 4v2 51108, 1v3 50889; 9 with
  overtime (2-4 overtime halves seen) and 9 with a shootout (12-16 kicks).
- A second run of every match has the same hash at every 100th step.
- Snapshots at 5 random steps per match (90): the loaded copy has the same snapshot and hash, and the same hash at each of the next
  200 steps with the match's pads.
- No human object was the AI's in open play (`$0650` bit 7, sub-screen 2 outside the shootout): 0 object-steps.
- Counts in open play (same-side ball changes = owner `$04D6` changes within a side; support orders = `$065C+x` changes; pass target
  = `$067A+team` low nibble):

  | Line-up | AI→human | AI→AI | human→AI | orders changed (to human objects) | pass target a human |
  |---|---|---|---|---|---|
  | 6v6 | 0 | 0 | 0 | 6047 (6047) | 0 |
  | 4v2 | 36 | 171 | 39 | 13828 (5829) | 0 |
  | 1v3 | 42 | 119 | 16 | 13687 (3359) | 0 |
  | classic 2v2 (3 seeds, to the shootout) | 17 | 48 | – | 6498 (2184) | – |

- Support orders reach human objects in the classic game as well, in proportion (a third of the objects, a third of the orders):
  03:A4A8 writes `$065C` for its target regardless of who drives it; not an oddity of the 12 mode.
- The pass target (`$067A`) never names a human object: 03:9BE4 filters on `$0650` bit 7, so it follows `HumanControl`.

## Hypotheses / open
- 03:9BE4's extra exclusions (`$2C < 2` when `$57` & $F0 = 0; `y = 1` with `$052C` bit 7) now exclude AI objects 0/1 when a human
  plays elsewhere (4v2's side 0 position 0 is the AI's). The effect (an AI on position 0 never marked as pass target) was not measured.
- `ClassicAi.PlayerCue` for non-leader humans: not measured (§5).
- Who may pause in the 12 mode (E6.g notes) and the on-field markers (E6.h notes) stay open.

## Tests
- `TwelveSoakTests`: 4 passed (3 line-ups + control), 8 s.

## Handoff
- E6 complete except the open items above; E5 carries the 12-byte step over the network.
