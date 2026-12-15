# E25.c notes

## Files
- `src/Game.Presentation/Modern/Hud.cs`: humans' numbers on the minimap in a 3 x 5 digit font with a 1-px outline
  (`TinyDigits`, presentation only); objects with animation & $7F = $7F get no mark (the ball too); the 8x8 `Outlined` removed.
- `tests/Game.Presentation.Tests/Modern/HudTests.cs`: map tests read the small digits; `HiddenObjectsGetNoMark`.

## Confirmed
- 07:EB8C builds the sprite list: an object whose animation & $7F = $7F is skipped (EBA3/EBC3), so the ROM does not draw it.

## Open (next leaf)
- Field vs minimap numbers: the field's markers are the ROM's (07:CBD6, movement 2..5 → controlled player $0568+n,
  animation from 07:CD23 = 84 80 81 82 83, i.e. a digit per RAM slot), the minimap shows `HumanControl` human numbers.
  They differ when slot order is not human order; needs a check of which digit each animation $80+n shows.

## Tests
- HudTests 13/13; FieldReadabilityTests + FillCanvasTests 29/29.
