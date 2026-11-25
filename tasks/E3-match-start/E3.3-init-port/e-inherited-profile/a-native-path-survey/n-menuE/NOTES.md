# E3.3.e.1.n notes

## Files
- `src/Game.Core/Start/ClassicMenuScreen0E.cs` (new): `Step` (05:B2B2, states B32F/B345), `Setup` (B2F0), `Tally`
  (B3DE), B3B2, B3BD, B3D3.
- `src/Game.Core/Screens/HalfTime/ClassicMenuScreen9.cs` (outside scope): `Draw` (8953) split into the marks loop and
  `Results` (899E..89E0); new `DrawResults` = 8947 (`JMP 899E`). Behaviour unchanged (menu 9 and 2 tests pass).
- `tests/Game.Core.Tests/Start/MenuScreen0ETests.cs` (new, 2 tests).

## Confirmed (ROM)
- Far $12 sub $0E = 80D3 → B2B2. Fresh entry: $054A bit 7 clear → $59 := 05:B3DC[0] = $0F, BB47. Else B3DE, then
  $0555 < $46 or $0558 < $10 → $59 := $02 + BB47; $0558 ≥ $24 → B3BD ($054A := 0, $5B := 3, $57 |= 1 when its bits
  0..1 are 0, $59 := $0F, BB47); otherwise 80DF + B2F0 and the screen runs.
- B3DE (only with ($052A | $052B) bit 0): Y = team − (team >> 2) − 1 (team = $052D & $0F; CLC/SBC); $053E,Y + 1,
  $0556 + 1; equal scores stop; $052E < $052F: $0557 + 1 unless it would wrap; $052E > $052F: $053E,Y |=
  05:B465[$053E,Y & 3], $0558 + 1, $0555 += (05:B46C[team] >> 2m & 05:B469[m]) + 2 + m (m = $57 & 3), $FF on carry.
- B2F0: cursor off, $6D := 4, $61 := 5, $052C := 0, $05AE and $80 := 7, sprite banks $26/$27/·/$2F, EE9A, ball at
  ($C8, $A0), 8947 (results screen without the marks), sound $0A.
- States (05:B2EC): 0 B32F fade-in + EB8C($0C) + 8014; 1 B345 (cursor 0/1; 817E/81D3, table 05:B35C): Start/A →
  sound $33, B3B2 (D047, D062; cursor 1 → $59 := 2 + BB47, cursor 0 → B3BD); B → sound $34, cursor 1; directions →
  sound $32, cursor ^= 1; then 822A/828D/EB8C object 0, EB8C $0C, 8014.

## Tests (ROM, far $12, banks 12/13)
- `MenuScreen0EMatchesRom`: 2000 calls match, 5194 NMIs. Fresh calls on constrained random RAM (constraints in the
  test summary), running calls from Core's opened screen plus 0..60 frames. Paths: all five fresh outcomes, tally
  none/draw/lost/lost saturated/won/won saturated, fade-in, Start on entry 0 and 1, B, toggle, idle.
- `UnsupportedStateThrows`: $05C9 ≥ 2.
- Full solution: Core 444/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Found on the way
- 817E reads the pad at $0008 + $05CC. During a far call $F7 holds $80 (C344), so the test's Core wrapper sets
  $F7 = $80 for the call and restores it after; with the game's $05CC (0/1) this does not matter.

## Hypotheses
- Sub E is the post-match tally (wins $0558, losses $0557, points $0555, per-team counts $053E); $0558 ≥ $24 (36 wins)
  or the choice of entry 0 leads to sub $0F (final/ending path); otherwise back to the team choice.
