# E32.j Standing on the ball

## Reproduction and findings

- In Game.Core with seed $2468, Japan 1 or Brazil vs Germany, A on steps 120-124 and A+B on 166-167 lands object 0 on the rolling ball at the end of step 181. The setup in BallShotStandingTests uses pad input until this contact and then moves defenders away for the sweeps.
- ClassicBallContact.FieldPlayer (06:ADC9, descending player above a grounded ball) sets $02 and ball $12. Player state goes $D0 -> $50, ball $12 -> $11. ClassicFieldMotion.AttachHeight (06:9F9B) follows the ball when bit $10 is set. Moving on it gives $50 or $58. The E32.i tests had a ball at the feet ($40).
- Before the change the initial contact still accepted an airborne raw press, with B going to $38 even when neutral. Later lone presses did nothing. From an established stand, jumping first lost possession (Ball8E21). The successful ordinary re-landing input was step 17 after A+B in the isolated test. A single poll could also be missed when the idle action was queued at the end of landing.
- The player and ball already have the required short-hop and contact animations in $37/$38/$39. In the stationary trace at shot release the player height was 31 and the ball was at 27 ($37) or 51 ($38).

## Changes

- ClassicPadRouter, Flow/T358Skills, ClassicMatchStep: Hack in open play takes the existing gesture from a human on top, including the first landing step. A tap can preempt queued locomotion. A+B keeps the ordinary jump rules. A lone button goes directly to the short hop, avoiding the High Jump substitution. Ground $40 again takes the existing $09/$0A actions.
- Flow/T358Passes: same target search, direction at release and presets as a ground pass. A still down at ball contact shoots the pass, otherwise it passes. Neutral held A uses facing. The owner + 1 fits the unused high nibble of the volley flags in the skill snapshot. The state belongs to the owner even when humans share a routing slot.
- SimulationVersion 4 and SimulationVersionTests. The golden match runs without the Hack rule. No added snapshot bytes.
- BallShotStandingTests, BallShotAssistTests, BallShotFromTheBallTests and T358SkillsTests. Updated docs/SKILLS.ru.md, docs/DECISIONS.md and research/notes/T358-SKILLS.md.

## Verification

- Before implementation the new tests failed on the missing pass and the wrong B action. An expanded one-poll sweep exposed the queued idle case, fixed and retested.
- Game.Core.Tests filter `BallShot|T358SkillsTests|T358PassesTests|SimulationVersionTests|ClassicPadInputRomTests|HumanControlTests|ClassicPadInputTests|HumanWindowTests|T358SupersTests` (66), Game.Net.Tests `MessageCodecTests|ResyncTests|RollbackSessionTests` (79). Both passed in development. Final runs and the Godot client smoke via task.py finish.
- Coverage includes 16 landing offsets, stationary and moving, High Jump, all eight directions, changing aim, neutral hold, tap, A+B, Original, shared human slots and mid-pass snapshot replay.

## Handoff

- The stand controls are a developer-requested addition to Hack. No claim of matching T358 for these inputs.
- Separate observation: the existing ordinary ground-pass counter can miss a released A if a direction changes on the four-step sampling tick. With the Holding setup, A for two steps, Left for five then Right, it can still give $85. The new stand pass checks A directly. Ground counter behaviour was left alone.
- No manual visual playtest. Check the feel of the hop and the neutral facing default in the client.

## Done when
- [x] Controls verified in simulation and documented.
- [x] Notes written. Card closure, merge and client rebuild use the task runner.
