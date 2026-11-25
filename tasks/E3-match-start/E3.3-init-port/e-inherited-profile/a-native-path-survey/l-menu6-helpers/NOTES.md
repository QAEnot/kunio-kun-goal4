# E3.3.e.1.l notes

## Files
- `src/Game.Core/Start/ClassicMenu6Helpers.cs` (new): `Setup` (05:9396), `Tables` (94C2 = 8205 over 05:94C5),
  `CursorFromRow` (955D), `RowFromCursor` (95E6), `RowText` (96AA).
- `tests/Game.Core.Tests/Start/Menu6HelpersTests.cs` (new, 5 tests).

## Confirmed (ROM)
- Option rows = states $05C9 2..9 (955D table 05:9563, 95E6 table 05:95EC; 0/1 do nothing):
  2 $0529 & 3; 3 $05FB low nibble; 4 $05FB high nibble (read via 05:959F 00 01 01 02 02 03, written from
  05:962E 00 10 40 50); 5 $0494 low nibble; 6 $0494 high nibble; 7/8/9 $0495 bits 0..1 / 2..3 / 4..5.
- 96AA: 8 tiles of 05:96F7[state] + cursor · 8 into $06B9, $06B8 = 8, PPU address 05:96E7[2 (state − 2)]
  ($23C8, $23D8, $23E8, $2BD0, …).
- 9396: cursor $FF, objects 0..3 animation $7F, $61/$62 := 5, sprite palettes := 1, banks $26/$27, EE9A, state
  saved; rendering off (ECA9, EE71, ECC1); rows 2..9: 955D, 96AA, EFAD; rendering on; state restored; 955D; sound 2.

## Tests (ROM, bank 05 at $8000)
- 94C2 (entry 9361, stop 9364), 955D, 95E6: 2000 each, states 0..9. 96AA: 2000, rows 2..9. 9396: 2000 with the PPU
  model, state 0/1 and rows. Core 451 passed / 5 skipped.

## Hypotheses
- $0529 region/opponent, $05FB field/weather kind, $0494/$0495 weather and match settings (see E3.1.b).
