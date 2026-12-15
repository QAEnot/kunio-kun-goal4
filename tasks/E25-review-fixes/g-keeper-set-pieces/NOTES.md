# E25.g notes

## Files
- `src/Game.Core/Flow/HumanSetPiece.cs`: `KeepersStay`: keepers' `$065A/$065B` bit 7 from `$068C/$068D` unless `$04D6` is that keeper.
- `src/Game.Core/ClassicFieldEvents.cs`: called after the set piece setup in a match with rules.
- `tests/Game.Core.Tests/Flow/HumanSetPieceTests.cs`: at every set piece entry of the 6 v 6 random matches the human
  keepers are the AI's only when they take it; every set piece still ends within 600 steps.

## Confirmed
- 01:BE88 sets bit 7 of `$065A/$065B` for every set piece; animation command $F2 (`ClassicAnimationScript`) restores
  them from `$068C/$068D` (0x80 = the AI's keeper). The classic mode (no rules) keeps the ROM's behaviour.

## Tests
- HumanSetPieceTests 3/3; FieldEvents|PauseFlow|HumanCommands|TwelvePlayers 17/17.
