# E28.c notes (measurement, 2026-12-15) — blocked on the developer

Tool: `BotKeeperTests.KeeperStats` / `KeeperShots` (env `KUNIO_KEEPER_STATS` / `KUNIO_KEEPER_GOALS` = matches, `KUNIO_KEEPER_MODE`,
`KUNIO_KEEPER_DUMP` = folder). 48 matches of 1 (idle) v CPU, field at Normal, both keepers at the tested level, 30000 steps each.

## Goals per 10k play steps (noise about ±0.6)
| keepers | goals |
|---|---|
| original | 8.43 |
| decisions every step (low nibble 1) | 9.77 (worse) |
| decisions on a new ball movement only | 8.70 |
| class-3 tables + reaction row 2 | 8.37 |
| class-3 + every step | 8.70 |
| class-3 + on a new ball movement | 9.28 |

## Shots and outcomes (G goal, K keeper's ball), original keepers
- ordinary 48-200 px: 93 % kept (G23 K351); sharp angle |y| >= 32: 96 %; ordinary < 48 px: 3 of 13; supers < 48 px: 38 %, 48-200: 65 %.
- class-3 tables make it worse: ordinary 48-200 88 %, sharp angle 89 % (the class-3 spots stand 34 px further out).

## Where the 197 goals of the original keepers come from
100 supers with the keeper in place (the strength duel, `ClassicBallContact.Duel`); 34 rebounds while the keeper is down or blown
away (movements $04/$05, $3C/$59/$5A/$3D); 33 long balls (last touch unclear); 18 keeper out of the goal; 12 ordinary shots with the
keeper in place. Decisions and positioning touch about 30 of 197.

## State of the branch
`Flow/BotKeepers.cs` with the experiment switch `t_mode`; not merged. Super id 3 alone gives 84 of 200 goals.
Unrelated: seed $2CCB reaches "Far call $00 (X=0) is not ported" at step 5153 with the original keepers.
