# E32.h NOTES: the shot from the ball against the T358 machine

## Files
- `src/Game.Core/Flow/T358Skills.cs`: the follow-up buffer (`FollowUp`) waits for the whole lift (E32.g: 8 frames, then dropped);
  `FollowUpFrames` removed, a waiting press is `$0570` A/B bits | 1 (`Load` rejects the old frame counts).
- `tests/Game.Core.Tests/Flow/BallShotFromTheBallTests.cs` (new, 4); `BallShotAssistTests` (B at 12 now kicks at 30);
  `T358SkillsTests.SnapshotCarriesTheSkillState` (pending byte $41).
- `tests/Nes.Oracle.Tests/T358SkillProbe.cs`: research scenarios `lift2-*` (per frame) and `step-*` (per field step, pads held per
  step; `StepPad` is the script shared with the Core repro), env `KUNIO_T358_SKILL_PROBE`.
- Docs: `research/notes/T358-SKILLS.md` (step check), `docs/SKILLS.ru.md` (both variants, controls), `docs/DECISIONS.md`.

## Confirmed (T358 machine vs Core, both skill modes; object 0, steps from the A+B)
- The machine runs one field step every 4 frames (router entry 09:B4C9: 12 calls a step); comparisons are per step.
- Holder standing, A+B: lift $0E, ball $0A from step 1 to height 68 ($44 at step 16), team flag cleared, player on the ground. Same.
- After the lift: B at 26 = $07 at 28 and the shot (ball 5); A at 28 = $0D at 30 (juggle; with right, a pass); B + right = walk $20
  first, then $07. Same. B at 3 (at once): T358 nothing visible (B lands while $0E runs), original $07 into the air at 6, E32.g Hack
  nothing (buffer expired) -> E32.h Hack $07 at 30, shot at 32.
- Holder A+B + up (or up-right): $30 with the ball (state $C0); B = $37 (ball $14), B + right = $38, A = $39 (ball 4), A held + right =
  ball $85 (held-pass shot). A+B + right = lob $10. Same.
- Loose ball at the feet (object 0 put 4 px behind a resting loose ball): A+B = $30, airborne pickup (`$052A` = $80 next step), then the
  same $37 / $38 / $39 / $85. Same. Walking with the ball, then A+B: same rules. Same.

## Cause of the report
No Core difference from T358 in the lift or the jump. "The ball does not rise / no kick": the developer's description (rises, foot,
head with forward, pass, pass-shot) is the jump-with-the-ball set ($37 / $38 / $39 / $85), reached by A+B with up/down while holding,
or A+B on a loose ball; A+B alone while holding is the lift (the ball rises alone, no pass-shot exists there). With the lift, the
immediate B/A of "A+B, then at once B" was silently dropped by E32.g's 8-frame buffer (T358 and the original kick the air).

## Tests
- Game.Core.Tests "ClassicPadInputRomTests|ClassicReplayTests|MesenMatchStepTests|T358SkillsTests|BallShotAssistTests|
  BallShotFromTheBallTests|T358PassesTests|T358SupersTests|SimulationVersionTests|HumanControlTests|ClassicPadInputTests|
  HumanWindowTests": 66/66 (after the snapshot-test fix).
- Game.Net.Tests "MessageCodecTests|ResyncTests": 70/70.
- T358 probe `step-*` (18 scenarios) run locally, logs compared by hand (not a CI test: needs the private T358 ROM, ~20 s each).

## Open
- Ask the developer which input they use for "stand on the ball": if it is A+B alone while holding and they want the jump set there
  (ball rises with the player), that is a Hack change away from T358 ($0E -> $30 for a standing holder): their decision.
- Whether $38 / $46 are the header animations (developer's "with the head") is not checked visually.
