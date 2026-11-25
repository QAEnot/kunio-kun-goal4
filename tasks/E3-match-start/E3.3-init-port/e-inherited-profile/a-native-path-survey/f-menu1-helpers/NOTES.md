# E3.3.e.1.f notes

## Files
- `src/Game.Core/Start/ClassicMenu1Helpers.cs` (new): `Setup` (05:8355), `Tables` (05:8593 = 8205 over 05:8596),
  `CursorFromMode` (860C), `CursorFromModeAndSide` (863A), `ModeFromCursor` (8673), `SideFromCursor` (868F),
  `DecodePassword` (B913 with B9AF, B9BD, B98D), `Objects` (far $1D = 06:BDFC).
- `tests/Game.Core.Tests/Start/Menu1HelpersTests.cs` (new, 7 tests).

## Confirmed (ROM)
- 05:8338 (handler of sub 1, leaf g): fresh entry ($59 bit 7 clear) runs 80DF and 8355; every frame 8593, then
  EC8F over 05:834B by $05C9 (83CA, 83DE, 8475, 84B8, 84FD).
- 8593 is `JSR 8205` followed by its table (05:8596): 8205 pops the return address, so the RTS returns to 8338.
- 8355: $05CA := $FF; $05CC, $61, $62, $052A..$052D, $055C := 0; $63 := 5; $6D, $05AE, $05AF, $0459, $0465 := 1;
  player 0 at ($80, $A4), ball at ($8C, $A5); far $1D; far $14; sprite banks 26 27 20 09; EE9A; sound 2; password
  $046E..$0477 := 0.
- Far $1D = bank 06 offset $15 → 06:8015 → BDFC: $05E2++, players 1 and 0 (AA19/802D/AAC8 only when $05E2 ≥ 4,
  EB8C always), then the ball (when $05E2 ≥ 4: $05E2 := 0, AB0B/8C9D/AB52; EB8C always).
- 860C: cursor from the highest of $57 bits 7..4 (0..3), none → $57 := 1, cursor 0. 863A: $5D := 1 if 0, cursor
  = 05:865B[4 · (bit position from 7) + $5D − 1]; $57 = 0 loops forever (throws). 8673: $57 = ($57 & $0F) |
  05:8687[2c], $5D = 05:8688[2c]. 868F: $5D = 05:8698[$05CA].
- B913 (password): characters $046E..$0477 → $2C..$35; characters 0..7 and 9 minus a key 05:B9C4[(X & 7) | $1C]
  ($1C = ($34 & $0C) · 2; the key table is code bytes of B9C4..B9E3), low nibble; checksum $2C..$33 mod 64 must equal
  ($35 & $0F) · 4 | ($34 & 3); then $0555 = $32 · 16 | $33, $053E..$0549 = 2-bit values | 05:B989 (00 80 C0 E0),
  $0558 = their sum. Carry = valid.

## Tests (each a complete ROM call, banks 10/11)
- 8593 (entry 8342, stop 8345): 2000, five table rows. 860C: 2000, five paths. 863A: 2000, both $5D paths, plus the
  $57 = 0 throw. 8673: 2000, four cursors. 868F: 2000, eight cursors. B913: 2000, valid and invalid (half made valid
  by choosing the tenth character). 8355: 2000 on the state the title leaves (AE49 clear, ADA5 for player 0 and the
  ball, sound silenced), PPU model and NMIs, both far $1D paths.
- Full solution: Core 434/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Hypotheses
- $046E..$0477 is the password (meaning of $0555/$053E.. — team/condition data — to confirm in leaf g/j).

## Handoff
- Leaf g (8338): states 83CA, 83DE, 8475, 84B8, 84FD use these helpers; `ClassicHalfTimeMenu.Enter` is 80DF.
