# E3.3.e.1.i notes

## Files
- `src/Game.Core/Start/ClassicMenuScreen2.cs` (new): `Step` (05:871A with states 875D, 876B), `CursorFromTeam`
  (882F), `TakeTeam` (884F), `Available` (8868), `Leave` (8885), `Highlight` (88D0), `ClearHighlight` (88FF).
  8AA8/8AB7 are inside `ClassicMenuScreen1.PasswordText` (leaf g); BB47 is `ClassicStartReset.Initialize`.
- `tests/Game.Core.Tests/Start/MenuScreen2Tests.cs` (new, 2 tests).

## Confirmed (ROM)
- Far $12 sub 2 is 8091 → 871A. In the game it follows sub E (05:B2B2) for one frame after menu 1's Start; with
  an invalid password ($0555 < $46) sub E switches to 2 (seen by running the ROM in the test).
- 871A: fresh 80DF + 8731; every call 87DC and EC8F over 05:872D: 0 875D, 1 876B.
- State 0 (875D): $05B2 bit 7 → $05C9++, D073, RTS — no objects or sprites drawn.
- State 1 (876B): cursor off → 882F (cursor = index i of $052D & $0F among the low nibbles of 05:89F9[2i],
  0 when absent) and 88D0. 817E (codes 0..8, no 81D3 clamp), table 05:8780: Start/A 8792, B 87A5 (sound $34),
  up/down 87AD, left/right 87C0, others 87CB. Then 822A, 828D (A = 0), EB8C for object 0, 8014.
- 8792: 8868 tests $053E[05:89FA[2 · cursor]] & 3 = 3 → sound $34, carry clear, stays. Otherwise sound $33, 884F
  ($052D = 05:89F9[2c] | $80, $055A = 05:A6D1[(team & $0F) >> 2]), 8885 (D047, D062, BB47, $59 := 3).
- 87AD: sound $32, 88FF ($44 := Y = 2 · code + 2 from EC8F — the sound request keeps Y; $0696.. := 16 × $FF,
  $0693..$0695 from the row's 05:892B entry), 81DD with X = 0, 88D0 ($06B9.. := 8 bytes of 05:893F[2r] and 8 of
  [2r + 1], $06B6..$06B8 from the entry). Rows r = cursor & 3; entries 05:8933.. (23C8, 23D0, 23D8, 23E0, 16 each):
  the attribute table highlight of the row.
- The cursor moves over a 12-entry grid (05:87E7, 4 directions each).

## Tests (ROM, far $12, banks 12/13)
- `MenuScreen2MatchesRom`: 2000 calls match, 5102 NMIs. Images from power-on (Core power-on, title, menu 1 with A, A,
  0..40 password edits, half made valid, Start), sub E run by the ROM (182 images where it did not switch to sub 2
  drawn again), 0..60 Core frames of this screen with random pads; compared frame with a random pad, Start
  included. Paths: fresh, fade running/done, cursor entry, take, refused (entry 3), B, up/down, left/right, Select,
  idle.
- `UnsupportedStateThrows`: $05C9 ≥ 2.
- Full solution: Core 441/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Hypotheses
- Screen 2 sub 2 is the team choice: twelve teams (code in the low nibble of 05:89F9, $052D the chosen team with
  bit 7), the $053E entry 3 meaning "not selectable"; $055A a team attribute from 05:A6D1.

## Handoff
- `ClassicHalfTimeMenu.Step`/`Handles` do not dispatch subs 0..2 and E yet (leaf o; sub E is leaf n).
