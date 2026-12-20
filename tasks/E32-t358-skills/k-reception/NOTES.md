# E32.k Running reception and the empty swing

## Scope and evidence

Added `tests/Game.Core.Tests/Flow/ReceptionTests.cs` and this task folder. No production changes.
The reported symptom can occur in isolation during a running reception. A recording would be needed to identify the exact state in a particular online match.

## Confirmed mechanism

1. After an eligible outfield contact on the ground, 06:ADC9 (`ClassicBallContact.FieldPlayer`) distinguishes a dry airborne ball received in $21 or $1D from an ordinary standing or walking reception. The former can start player $26 and ball $15. Standing or walking gives $0B and ball $09, which settles into $03. Winning an incoming shot's power duel is a separate issue. The experiment starts with a loose descending ball.
2. Ball $15 (06:938D, `ClassicBallCarry.Juggle`) follows the player, integrates a vertical arc and searches for contacts. It increments $0526 and sets ball $06 at 14. While $15 lasts, ordinary grounded field collection is suppressed by ADC9. On expiry, 06:AB52 no longer restores the runner's possession bit ($0486+X bit 6) or the team's flag. $04D6 alone is misleading because it can still name the same player. A new running reception can start on the next step. At height 16 the unopposed test saw a second $15 at height 8.
3. Pad B can start player $09 while the runner still owns the ball. 06:8296 calls A1F7 with variant 2, Y=0. In this setup a ball at least 16 pixels above the player at the start of the swing selects subtype 0. A lower ball in front selects subtype 1. The observed release commands occur one and six steps after the action starts, respectively. The height at action selection matters, and the pad gesture takes time to resolve.
4. The animation command $F0 (07:CEBD script interpreter, `ClassicAnimationScript`) requests a ball action only while bit 6 is set. Player actions precede the ball update. A release on the last owned step can succeed. An unfinished swing continues after expiry without launching the ball. In the late case the player is still in $09 with no possession. No network delay or defender was needed.
5. The existing Hack follow-up assist for A+B is specific to the deliberate lift ($0A). It does not cover $15. The port allows four steps for a second button in Hack and two in Original. Releasing a lone B sooner can resolve it earlier.

## Timing

Count from **1**, the first field input after the contact that sets $15. The test parameters are zero-based. These are logic steps, not rendered frames. Core, dry ball, runner moving right, B held for three steps, either continuing right or releasing the direction. Each cell gives the inclusive presses for which player 0 produced no shot event within the observation period. The script tests every press 1 through 14.

| Height at contact (px) | Original misses | Port Hack misses |
| --- | --- | --- |
| 4 | 7–12 | 6–11 |
| 10 | 10–12 | 9–11 |
| 16 | 12 | 11 |

All earlier presses in those rows succeeded. Later successes can be loose-ball attacks or new receptions, so they are unsafe under pressure. With a one-step tap at height 10 both port modes missed at 11–13. A six-step hold there missed at 10–12 in Original and 8–10 in Hack. A short early B is the simplest practical advice. Walking into the ball also avoids this cycle. No universal frame window is implied.

## Verification

- `python scripts/task.py test Game.Core.Tests "ReceptionTests|BallShot|ClassicBallContact|ClassicBallCarry"` passed 28/28, including nine new cases. The new sweep covers 168 combinations. Tests use actual match steps for contact and subsequent input. Setup uses seed $2468, moves other outfield players away and places a falling ball nine pixels ahead before contact. A separate local experiment with the E32.h Holding fixture, A+B for two steps then Left on step 27, neutral on 28 and Left from 29 (zero-based) also yielded $15 on step 29 without placing the ball.
- Original ROM oracle from the same post-contact RAM at height 10, controller 0 through 04:B4C9 and objects through 06:BD6A. The five differential cases compare movement, subtype, possession state, ball movement, height and counter each step through the shot or step 24. B on step 6 launched on 9, B on 9 launched on 12, B on 10, 11 or 12 swung and missed. These are subroutine replays, excluding the broader game loop.
- Local T358 ROM experiment in `T358Machine` with latched outer banks, `T358Menus.ToMatch(m, 8, 12)`, 30 frames then B for two frames. Count 12 router entries at 09:B4C9 per field step. From an idle player 0 and loose ball after kickoff, apply Right, neutral, then Right continuously. Move outfield players 1–9 away. On the ninth input put ball $06 nine pixels ahead at the player's Y and Z=12 ($796C), vertical velocity −2, clear planar velocity, power, flight and electric timers. Verify $26/$15 at height 10. Run separately with B held three steps from 6, 11 and 12 after reception. B on 6 gave subtype 0 and $85 on 9. Both late presses gave subtype 1, $06 on 14, no launch through 27. Subpixel motion differed slightly from Core. These three machine probes are manual research observations. The port Hack column above is a separate sweep.
- No live multiplayer or visual playtest. No estimate of frequency in actual matches or claim about the original designers' intent.

## Handoff

Keep the original rule available. If desired, prototype a narrow Hack change for a human who actually starts $09 with ball $15. On natural expiry during that swing, transition to normal controllable possession until the kick if the ball is still with that player. Preserve contact checks and cancel on a steal, knockdown or separation. Verify the transition visually and test opponents on the expiry step, passes, repeated receptions, rollback and simulation version compatibility. Removing $15 altogether would also change running control, the height-dependent shot and opportunities to contest the ball. No change has been approved or applied.

## Done when

- [x] Reproduced both successful and missed swings.
- [x] Verified timing, documented limitations and ran filtered tests.
