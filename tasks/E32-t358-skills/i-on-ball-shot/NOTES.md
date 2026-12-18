# E32.i NOTES: A/B on the ball without the jump (Hack)

## Files
- `src/Game.Core/Flow/T358Skills.cs`: `OnTheBall` (after the router's pad copies); pending byte bit $80 = the jump's press.
- `src/Game.Core/ClassicPadRouter.cs`: the hook. `src/Game.Core/SimulationVersion.cs`: 3 (v0.3.1 shipped 2).
- Tests: `BallShotFromTheBallTests` (+2: holder standing, just landed; `Loose` setup now Original), `BallShotAssistTests` (lone A of a
  holder is now the jump pass in Hack), `SimulationVersionTests` ([3]).
- Docs: docs/SKILLS.ru.md, docs/DECISIONS.md, research/notes/T358-SKILLS.md.

## Found (Core trace, Hack)
- After A+B onto a loose ball (or A+B+up holding): $30 state $C0 for steps 0-15, landing $02 state $40 (16-20), then $01/$81 state
  $40. A loose ball at the feet is picked up in one step ($52A = $80, state $40). So both "on the ball" states are the holder on the
  ground, state $40; the airborne state ($30, $C0) already takes a raw A/B press at once in the ROM.

## Behaviour
- Hack, human pad, holder on the ground (state exactly $40, `$04D6` = object, team flag): a lone A ($40) / B ($20) of `$20` becomes
  the pair $80 with held = A+B+up for that route -> $30; the next route ($30, $C0) gets the press back as a raw press in `$1E`.
  B -> $37 (ball $14), B with forward still held -> $38, A -> $39 (ball 4), A held + direction -> ball $85. Lone press reaches the
  router 2 steps after a tap, 4 steps after a held press (E32.g PairWindow), so forward must still be held then.
- Not covered: running holder (state $48), the AI.

## Tests
- Game.Core.Tests "BallShotFromTheBallTests|BallShotAssistTests|T358SkillsTests|T358PassesTests|SimulationVersionTests|
  ClassicPadInputRomTests": run by finish.

## Open
- The ordinary ground shot $09 / pass $0A of a holder is gone in Hack (developer's rule taken literally): confirm in play.
- Running holder: include if wanted.
