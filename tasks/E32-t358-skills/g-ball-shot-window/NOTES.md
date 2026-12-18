# E32.g NOTES: input assist for the shot from the ball

## Files
- `src/Game.Core/ClassicPadInput.cs`: `ClassicPadGestures.Update(ram, pad, rom, pairWindow)` overload (negative = ROM byte 07:FBA9).
- `src/Game.Core/ClassicPadRouter.cs`: with `CurrentSkills` (Hack) the router calls the overload with `T358Skills.PairWindow` (4) and
  then `T358Skills.FollowUp`.
- `src/Game.Core/Flow/T358Skills.cs`: `PairWindow` = 4, `FollowUpFrames` = 8, `ReachHeight` = $1D, the follow-up buffer of pads 0..3
  (`Pending`), `Size` 3 -> 7 (snapshot +4 bytes, `ClassicMatch.SnapshotSize` 2065 -> 2072), `Active`/`Load`/`Clear`.
- Tests: `tests/Game.Core.Tests/Flow/BallShotAssistTests.cs` (new, 5); `T358SkillsTests` (7-byte state), `HumanControlTests` (size and
  pinned hash of the Hack random match), `T358PassesTests` (Config with `SkillRule.Original`: the ROM pass timing),
  `ClassicPadInputTests.T358SkillsRouterHookAgainstRom` (random state kept outside the assist: `$0578` >= 3, no lift).
- Docs: `docs/DECISIONS.md`, `docs/SKILLS.ru.md`, `research/notes/T358-SKILLS.md` (frame windows).

## Measured (Core + ROM, object 0 holding the ball standing, steps from the A+B press; confirmed by tests)
- Pair window, ROM: B up to 2 frames after A is A+B; 3 frames after: the lone A fires at step 2 (pass $0A), the A+B at step 3 is lost.
- Lift ($0E, A+B alone): player in $0E steps 0-3; ball (movement $0A, owner kept) peaks at $44 at step 16, lands at 34.
  The kick $07 meets the ball only if it starts at steps 27-34 (falling, height $28..0); a lone B reaches the router 2 frames after
  the press, so the B tap must come at steps **25-32 (8 frames)**. Earlier B: $07 into the air for 8 steps. A ($0D) meets it from 29.
- Jump with the ball ($30, A+B with up/down, 16 steps in the air): B/A in the air are raw presses (04:B5CF), any new press at
  steps 1-15 gives $37/$39 at once (15 frames, no problem there). B still held from the A+B gives nothing in both modes.
- So the hard windows are the 2-frame pair window and, for the lift, the 8-frame window late in the ball's fall.

## The assist (Hack only; Original and rule-less matches take the ROM path)
- Pair window 4: A and B up to 4 frames apart = A+B. Cost: a lone A/B held 4+ frames reaches the router 2 steps later, a 3-step tap 1
  step later (on release), 1-2 step taps no delay. Measured: the pass leaves at step 8 instead of 6; the T358 held-pass shot still
  needs A held 6 steps (`ALoneHeldAIsTwoStepsLater`). Air actions (raw presses) are not delayed.
- Follow-up buffer: while the ball is the pad's object's lift, a lone A/B before the falling ball is in reach (seen height <= $1D,
  z speed `$043A` negative) is taken out of `$0570` and given back on the first routed frame it is in reach, at most 8 frames later;
  then, or when the lift ends, dropped. Result: B tap window steps **19-32 (14 frames)** instead of 25-32; buffered presses kick at
  step 30 (ball shot at 32). Presses at 3-18 are dropped (Original kicks the air there).

## Tests
- `Game.Core.Tests` "ClassicPadInputRomTests|ClassicReplayTests|MesenMatchStepTests|T358SkillsTests|T358PassesTests|T358SupersTests|
  BallShotAssistTests|HumanControlTests|ClassicPadInputTests|HumanWindowTests|PauseFlowTests|PenaltiesTests": 83/83.
- `SimulationVersionTests`: 1/1 (the golden match has no rules, unchanged).
- `Game.Net.Tests` "MessageCodecTests|ResyncTests|ServerCoreTests|NetClientSpectatorTests|RollbackSessionTests": 99/99.

## Hypotheses / open
- Which move the developer means ("stand on the ball, jump"): A+B alone is the lift $0E (no jump), A+B with up/down the jump $30.
  "At once" fits $30 (B any time in the air); the timing problem fits $0E. Ask the developer; if $30, the 15-frame air window is
  already wide and only the pair window mattered.
- Not changed: B still held from the A+B is not a follow-up (making it one would turn every A+B released B-last into a shot).
- `SimulationVersion.Current` was not bumped (Hack results change; E32.c-f did not bump either): the coordinator decides.
- Seen in passing: `HumanControlTests.Played` with `SkillRule.Original` hashes differently from the pre-E32 pinned value that Hack
  matched before this task; not investigated.
