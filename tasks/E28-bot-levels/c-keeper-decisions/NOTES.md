# E28.c notes (measurement, 2026-12-15/16)

Tools (`tests/Game.Core.Tests/Flow/BotKeeperTests.cs`, skipped unless the variable is set):
- `KeeperStats` (`KUNIO_KEEPER_STATS` = matches; `KUNIO_KEEPER_RUNS` = "margin:lead,..." at Hard): whole matches of 1 (idle) v CPU,
  30000 steps, the field at Normal, both keepers at one level; goals per 10k play steps.
- `KeeperBranches` (`KUNIO_KEEPER_BRANCH` = matches, `KUNIO_KEEPER_STEPS`, `KUNIO_KEEPER_DUMP` = folder): every powered shot of the
  matches (original keepers) is replayed from its first step with each rule of a list, 200 steps or until G goal / keeper's ball /
  defenders' ball or play stops / attackers' ball; P = knocked away (ball movement $10), C = caught/duel, hp = keeper HP lost.

## Round 1 (2026-12-15): faster decisions, best-class tables — dropped
48 matches, goals per 10k (noise about ±0.6): original 8.43; decisions every step 9.77; on a new ball movement 8.70; class-3 tables +
reaction row 2 8.37; class-3 + every step 8.70. Of 197 goals of the original keepers 100 were supers against a keeper in place (the
power duel), 34 rebounds while the keeper was down, 33 long balls, 18 keeper out of goal, 12 ordinary shots.

## The mechanics (ROM, confirmed)
- 04:B737 context 5 (a keeper on its own play): B gives $22 (no direction), $28 (up/down), $41 (left/right); A+B gives $52 / $3E
  (up/down); A $22 / $29 (up/down); in the air (class 1) every rule is $54. `$0570` bits: 7 A+B, 6 A, 5 B (07:FAEE).
- 06:B097 keeper column: category 7 (06:AF36, knock away: ball movement $10, owner = keeper, only when the keeper faces against the
  ball's X velocity; no duel, no HP) for $19 $22 $28 $2B $3B $3E $41 $54 $5C; category 6 (06:AEAA, catch: duel 06:AF63, HP −
  06:B030 by duel kind, lost when 06:B03C[skill] + HP < power; a powered catch fumbles at random below 06:B040[skill]) for $01 $0C
  $0F $1D $20 $21 $29 $30 $3F $40 $45 $52 $53 $57 $5B. $41 becomes $5C for a keeper with skill bit 3 (06:A03F).
- The original AI's close save is $52 (catch) or, for best-class keepers (`$04FD+X` bit 7), $54 (03:89DD).

## Round 2 (2026-12-16): the B save by action and lead (8 matches, 488 shots, original: ordinary G6/83, supers G36/145)
$22 is a forward lunge on the ground: a ball at height $15 passes over it (the original's standing keeper caught the same ball, −9
HP). Goals by action at its best lead: $54 (jump) L3-L4 ordinary 13-16, ground-launched supers 9-11 of 124; $5C L5 8; $3E L2 13;
$41 L3 29; $28 L1 42; $22 L1 64; $3B 72. Leads below 3 let the ball reach the keeper first (catch), above 5 the jump is over.

## Rules on the same 723 shots (24 matches): goals, HP lost
| rule | ordinary (282) | supers launched airborne (81) | other supers (360) |
|---|---|---|---|
| original | 25, 188 | 30, 343 | 107, 1906 |
| $54 at |dy| < 12 else $3E, L3, never catch (Hard) | 24, 0 | 15, 16 | 28, 219 |
| same, L2 | 25, 55 | 21, 158 | 41, 569 |
| |dy| < 8 / < 20 | 22 / 33 | 15 / 15 | 28 / 28 |
| catch while the duel is won | 22, 156 | 20, 221 | 46, 1319 |
| catch while won by ≥ 40 | 23, 34 | 15, 73 | 34, 498 |
Per launch movement the supers of $33/$34 (26 goals of 69 originally) fall to 11, $45/$46 (51 of 128) to 11, $37/$38 (37 of 141) to 9.

## Whole matches, catch margin at Hard (96 matches, goals per 10k, noise about ±0.4)
catch while the duel is lost by ≤ 64: 8.56; ≤ 32: 7.31; ≤ 16: 6.19; won: 5.38; won by ≥ 16: 5.77; ≥ 40: 5.56; never: 5.44;
never with lead 2: 6.30, lead 4: 5.60. The more the keeper catches, the more it concedes: the catch rate is the regulator.

## The levels (96 matches)
| keepers | goals per 10k | keeper HP at the end |
|---|---|---|
| Normal (original) | 8.59 | 61 |
| Medium (catch while lost by ≤ 24) | 7.17 | 61 |
| Hard (never catch a powered ball) | 5.44 | 65 |

Unrelated, all levels alike: 1-2 of 96 matches stop at "Far call $00 (X=0) is not ported" (seeds $2CCB, $610C, $1888).
