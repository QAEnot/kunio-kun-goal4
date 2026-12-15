# E25.h notes

## Files
- `src/Game.Core/ClassicPadRouter.cs`: with rules, a rule that gives a keeper a dive/catch action ($28/$29, $3E/$3F,
  $52/$54) while up or down is held sets `$04B0+X` = 04:B727[`$1D` & $0C] ($00 up, $80 down).
- `tests/Game.Core.Tests/ClassicPadInputTests.cs`: `KeeperDiveFollowsUpDownWithRules` (40 000 random keeper states:
  with rules only the dive angle differs from the ROM port).

## Confirmed
- 04:B721 stores a rule's action and returns; B712 (angle from the d-pad, B727 = FF 40 C0 00 80 60 A0 00 00 20 E0 ...)
  runs only on the no-rule paths. The keeper context 5 rules (04:B80D) are `52 3E 52 52 22 29 22 22`.
- The AI dive (03:8A27..8A42) sets `$04B0` to $80/$00 before actions $28/$29.

## Hypotheses (check in the game)
- The dive handlers take their side from `$04B0` as the AI's path suggests; if the human dive still picks the
  wrong side, the handler reads another source (then a Mesen trace of keeper A+B with up/down is needed).

## Tests
- ClassicPadInputTests 6/6 (incl. the ROM differential router test, classic mode unchanged).
