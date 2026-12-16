# E28.d notes: keeper blind spots (2026-12-16)

## Tool
`BotKeeperTests.KeeperGoals` (KUNIO_KEEPER_GOALS = matches, KUNIO_KEEPER_LEVEL, KUNIO_KEEPER_DUMP = folder; research overrides
KUNIO_KEEPER_AIM / _REACH / _ROLL, -1 = off; KUNIO_KEEPER_TRACE = "seed:step:keeper" dumps 70 steps): CPU against CPU (no humans),
both keepers at the level, the field Normal (no T358 speed, no tactics); every goal with the 64 steps before it. 200 matches per run,
~950k play steps; noise about ±0.25 per 10k.

## Where Hard keepers conceded after E28.c (6.35 goals per 10k; Normal 10.14)
326 of 621 goals came after the keeper had knocked the ball away (ball movement $10 in the last 64 steps): a second shot while it
lay ($53 after the dive) or got up ($02, $01). 06:92D4 (the knock-away, confirmed in Core): the ball takes the keeper's facing,
angle facing|$40, speed factor 2; then Y velocity += (ball Y − keeper Y)·64 and X velocity is cut by twice that. A centred contact
sends the ball straight back at the shooter.

## Rules measured (Hard, goals per 10k)
| Rule | Values | Result |
|---|---|---|
| Aim: meet the ball off centre, on the goal-middle side ($C4) | 0 / 4 / 6 / 7 / 8 / 9 / 10 / 12 / 16 | 6.35 / 4.82 / 3.61 / 3.38 / 3.30 / 4.36 / 5.85 / 9.60 / 16.85 — kept 7 (below the cliff at 9) |
| Reach: act within N px whatever the speed (a 4 px/step ball hit the keeper 16 px out before Lead 3, movement $59) | off / 16 / 20 / 24 / 28 / 32 | 3.38 / 3.23 / 2.98 / 2.76 / 2.93 / 3.22 — kept 24 |
| Roll: a free ball without power whose course crosses the line between the posts | off / knock away / walk to it only | 2.76 / 2.27 / 2.90 — kept knock away, Hard only |
| Low: dive $3E instead of jump $54 below height N | off / 4 / 8 / 12 / 16 / 24 | 2.27 / 4.12 / 5.67 / 7.82 / 8.98 / 15.14 — dropped |

## Result (200 CPU matches)
| Keepers | Before E28.d | After |
|---|---|---|
| Normal | 10.14 | 10.14 |
| Medium (aim + reach) | 8.59 | 6.86 |
| Hard (aim + reach + roll) | 6.35 | 2.27 |

`KeeperStats` (E28.c's tool, 1 idle human v CPU, 96 matches): Normal 8.59, Medium 7.17 → 6.12, Hard 5.44 → 4.41.

Hard's 204 goals left: 65 a ball that lost power and passed under the jump (the dive measured worse), 48 powered shots, 44 after a
knock-away, 22 the keeper down after its own run-out tackle ($3C/$3D then $04/$05 for 25 steps), 14 hit by the ball ($59, from 88),
5 the keeper far out (ball behind it), 6 other. The ball behind a keeper out of its goal is 5 of 204, so no own rule for it.
