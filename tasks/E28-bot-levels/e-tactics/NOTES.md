# E28.e notes: tactics by level (2026-12-16)

## Rules (`src/Game.Core/Flow/BotTactics.cs`, own rules, not in the ROM or T358)
Hook: `ClassicAiTeam.TeamStep` after `TeamOrders` (03:81A9), before `ExecuteRequests` (03:A017), play only (`$59` = 2), Medium and
Hard, field players with `$0650+X` bit 7. Only the original's orders are chosen; keepers untouched.

| Reading | Medium | Hard |
|---|---|---|
| dangerous carrier: opponent field player owns the ball within reach of the own goal line (side 0 X $70, side 1 X $390) | reach $110 (a third of $320), up to 1+1 on the carrier | reach $190 (the half), up to 1+2, +1 in the last quarter |
| on the carrier = orders 3, 6, 7, 8, 9, $2A; helpers are the nearest players with orders 0, $0A, $0B, $0C, $20, $22 | order $09 (8529 tackle, marks when far) | same |
| clock (`$05C1`·60 + `$05C0`·10 + `$05BF` against `MatchRules.HalfSeconds`/`OvertimeSeconds`), second half or overtime: stage 1 at ≤ 1/2 left, 2 at ≤ 1/4 | reload nibble of `$0668+X` −1 | −stage (min 1) |
| score read | stage ≥ 1 | from the second half's start (`$0559` ≠ 0) |
| ahead, opponent's ball or loose | `$0A` → `$20` (goal side of the ball) for roles ≠ 0 | for all |
| ahead, own ball | — | role $10 with `$0C`/`$0B` → `$0A` |
| behind, own ball | `$0A`/`$0B` → `$0C` (support the carrier) for roles 0, $10 | for all; +1 tackler when defending |

Scores are BCD (`$052E`/`$052F`).

## Measurement (`BotTacticsTests.TacticsStats`, KUNIO_TACTICS_STATS=400)
CPU against CPU (no humans, no penalties), the tactics at a level on one side and off on the other, sides alternating; T358's speed
and keepers Normal so only the tactics differ. 400 matches per run, ~5,000 play steps each; W–L noise about ±20.

| Run | Goals for:against | Won–drawn–lost |
|---|---|---|
| Normal (control, both off) | 969:987 | 179–30–186 |
| Medium | 1049:910 | 202–27–168 |
| Hard | 1133:765 | 200–29–169 |
| Hard, tacklers only | 1050:747 | 209–25–163 |
| Hard, timers only | 972:978 | 177–37–181 |
| Hard, dropping back only | 1056:959 | 196–25–175 |
| Hard, attacking when behind only | 958:992 | 177–27–189 |
| Hard, tacklers + timers | 1039:764 | 204–28–165 |
| Hard, score rules only | 1044:968 | 192–21–182 |

Findings: the tacklers carry the strength (conceded −24%); the timers have no measurable effect (kept: the developer's "more active
near the end"); the score rules are behaviour, about neutral in strength (attacking when behind slightly concedes more).

Pre-existing: 2–7 of 400 matches stop at "Far call $00 (X=0) is not ported" in every run, the control included (seen in E28.c).

KUNIO_TACTICS_OFF="mask,..." runs Hard with parts off (1 tacklers, 2 timers, 4 dropping back, 8 attacking).
