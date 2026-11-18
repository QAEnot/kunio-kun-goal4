# E1.5.b acceptance notes

Files: `tests/Game.Core.Tests/HeadlessMatchRunTests.cs` (new regular test `DefaultSeedsReachTheResultsScreen`:
seeds 12345, 1, 42 × the first three start captures, pads 1 and 2, ≤ 20,000 steps; ~5 s).

Opt-in runs (`KUNIO_RUN_FULL=1`, seeds 100..124 = 25 seeds × 26 start captures = 650 runs per row):

| pads | results screen |
| --- | --- |
| 1, 2 | 650/650 |
| 1, 2, 3, 4 | 650/650 |
| 1 only | 78/650 (step limit) |
| none | 0/650 (step limit) |

All 26 captures reconstruct the same first logic-step state, so per seed the outcome is identical.

The step-limit runs are not missing ports: a goalkeeper of a human team holds the ball (ball movement 2,
owner $0A) after the clock reached 0:00, stoppage time frozen (07:D7A4 adds it while a keeper holds the
ball), waiting for that team's pad. With nobody pressing that pad the half never ends — the ported logic
matches the ROM in every differential test, so this is taken as original behaviour (hypothesis: confirm
with a Mesen recording of an idle human keeper when Mesen is restored).

Frontier after E1: screen 3 (results, far $2F) is the first unported screen; see E1.6.
