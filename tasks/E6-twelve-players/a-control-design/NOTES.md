# E6.a notes

## Files
- `research/notes/TWELVE_PLAYERS.md` (new): the original's control model with addresses, probe results, design, leaves, open questions.
- `tasks/E6-twelve-players/{b..i}-*/TASK.md` (new): eight implementation leaves.

## Decisions (with reasons)
- Extended state outside the RAM (`HumanControl`), like `T358Passes`: the RAM pad arrays are four wide and the classic layout must stay.
- Pad window: wrap the literal ports instead of rewriting them, so the classic path and its oracle tests stay as they are.
- Resident slots 0/1 = captains (developer 2026-12-08): the original's team input (`$0570+team`) and AI leader (`$0568+team`) read them.
- Set pieces: the AI takes them for a human taker (developer 2026-12-08), as the original does for the keepers.
- Local pads: up to 4 (developer 2026-12-08).

## Verification
- Taker table 01:BF7E read from the ROM: `06 02 08 04 02 06 04 08 0A 02 0A 04 02 0A 04 0A` (OR side) — never objects 0/1.
- Probe (temporary test, deleted): humans on objects 2/3, 4/5, 6/7, 8/9 move as the pad says (X changes of $170-$275 in 900 steps);
  random matches stall at the first human-taken set piece (`$59` 6, `$5C` $44, the router gives action $30, nothing completes);
  with the taker handed to the AI all four reach the end (4460-6611 steps); untouched 2 v 2 control ends after 10662 steps.
- `python scripts/tasks.py --check`: no warnings.

## Open
- AI shortcuts for objects 0/1 with humans on positions 1-4 (E6.i measures).
- Why a human taker's $30 does not finish a set piece (not needed now).

## Handoff
Next: E6.b. The E5 leaves stay paused; `docs/NETPLAY.md` needs an update for `MatchConfig`, pauses, captain and the 12-pad step before E5.b.
