# E3.3.e.1.g notes

## Files
- `src/Game.Core/Start/ClassicMenuScreen1.cs` (new): `Step` (05:8338 with the states 83CA, 83DE, 8475, 84B8, 84FD),
  `Leave` (86AA), `PasswordText` (8A79 with 8AA8/8AB7).
- `tests/Game.Core.Tests/Start/MenuScreen1Tests.cs` (new, 3 tests).

## Confirmed (ROM)
- Far $12 sub 0 (05:8083) only sets $59 := 1; sub 1 is 808B → 8338. 80DF loads screen 05:816E[1] = 2.
- 8338: fresh ($59 bit 7 clear) 80DF + 8355; then 8593 (8205 over 05:8596) and EC8F over 05:834B by $05C9.
- State 0 (83CA): $05B2 bit 7 → $05C9++; D073; 8041 (far $1D), 8014 (far $14). No cursor.
- States 1..3 use 817E + 81D3 (codes 0..5) and tables 05:83F7, 848E, 84D1; state 4 uses 817E only (codes 0..8),
  table 05:850F. The cursor is object 2 (X = 2 throughout; C2E4 and EC8F keep X).
  - 1 (83DE): cursor off → 860C, 8673, 82EF. Start 8403, A 840E, B 843D, move 844A (81DD, 8673).
  - 2 (8475): cursor off → 863A, 868F, 82EF. Start 8403, A 840E, B 849A (82EF, cursor off, state 1, 843D),
    move 84AA (81DD, 868F).
  - 3 (84B8): cursor off → 866B (cursor = $57 & 3), 86A0 ($57 = $57 & $F8 | cursor), 82EF. Start and A both 8403,
    B 84DD (82B0 A = 0, state 2, cursor off, 843D), move 84EF (81DD, 86A0).
  - 4 (84FD): cursor off → 0. Start 8403, A 8521 (sound $33, cursor off, state 3), B 8533 (cursor off, state 2,
    843D), up/down 8540/8568 (password character $046E,cursor ± 1 & $0F, 8A79, $0695/$0694/$0693 := $0C/$0F/$21,
    sound $32), left/right 8574/8584 (cursor − 1 / + 1 wrapping 0..9, sound $32).
- 840E (A): sound $33, $0479 := $11 (player 0 action), 82B0 (A = 0), cursor off, state 2 with $57 bit 7 → 4,
  else state + 1. 843D (B): sound $34, $0479 := $11.
- 8455 tail: cursor on → 822A, 828D (A = 1 in state 4, else 0), EB8C for object 2; then 8041, 8014.
- 86AA (Start): D047 + D062 (fade out, FBDF NMIs), B913 (result unused), $052A/$052B := 0, $0532..$053D :=
  0,0,1,1,..,5,5 ($57 bit 7: $053A := 3, $0538 := 4), $054A := $FF, $05D5.. and $0650.. (12 each) := 8,
  $05D3/$05D4 := $55, then $58/$59 = 05:8712[2Y] with Y = highest of $57 bits 7/6/5 (none: 3): 02/0E, 02/05,
  02/05, 02/06.
- 8A79: password characters | $80 into $0696 as 3 + $FF + 3 + $FF + 4, $0695 = $0C, $0694/$0693 = $236B.

## Tests (ROM, banks 12/13 through far $12, or 10/11)
- `MenuScreen1MatchesRom`: 2000 far $12 calls match, 3492 NMIs. Images from the title (sub 8, sub 9, sub A + Start,
  all Core and ROM-tested) and 0..80 Core frames of this screen with random pads; compared frame with a random pad
  (Start included); a third with a randomised cursor / $57 low bits; half with a valid password. Paths: fresh,
  fade running/done, every code of every state, both cursor wraps, `2:A password`, `1:none` (860C), all four
  `$58/$59` exits, valid and invalid passwords.
- `PasswordTextMatchesRom`: 2000 calls of 8A79.
- `UnsupportedInputsThrow`: $05C9 ≥ 5 throws; $57 = 0 in state 2 hangs the ROM at 8644..864A and Core throws.
- Full solution: Core 437/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Constraints of the test (evidence)
- $4F = $80, $4C bit 7 set and bit 2 clear: the title's state (80DF also sets $4F).
- $57 bits 0..1 ≠ 3: power-on clears the zero page, 860C writes 1, 86A0 writes cursors 0..2. With 3 the state-3
  cursor reads past the three-entry table 05:85D2 (and on to targets that hang 81FF).
- NMIs only at ECBF and D068 (`NmiAt`). `NmiOnWaitLoop` is wrong here: 81FF `BMI $81FF` is a branch to itself that
  is not taken for the game's targets, and the oracle raised an NMI there mid-frame (the call then ran away).

## Hypotheses
- Entries of state 1 ($57 bits 7..4) are the game modes; bit 7 leads through the password state 4 and to
  screen $0E; state 3 (bits 0..2) a difficulty-like setting. Not confirmed by gameplay yet.

## Handoff
- `ClassicHalfTimeMenu.Step`/`Handles` do not dispatch subs 0 and 1 yet (shared file): sub 0 = `$59 := 1`, sub 1 =
  `ClassicMenuScreen1.Step` (integration leaf E3.3.e.1.o).
- `MenuScreenRomCheck` (half-time menus) uses `NmiOnWaitLoop`; it only stays correct while PPUCTRL bit 7 is clear
  in those images. Oracle option to raise NMIs only on a taken branch-to-self would remove the trap.
