# E3.3.e.1.d notes

## Files
- `src/Game.Core/Start/ClassicTitleMenuEntry.cs` (new): `Run` = 02:ACBD for sub-screen A, `PushStartText` = AE9B,
  `KickScript` = ACF8 (sub A branch: AD07..AD3A with states AD17, AD28, AD3B), `Hold` = AD3B..AD90.
- `src/Game.Core/Start/ClassicTitleSetup.cs` (scope extended): `Step` dispatches 7 and A here.
- `tests/Game.Core.Tests/Start/TitleMenuEntryTests.cs` (new, 2 tests); `TitleSetupTests.OtherSubScreensAreRejected`
  now 4, 7, C.
- New deferred leaf `p-title-demo-kick` (E3.3.e.1.p): sub-screen 7 (ACF8 with $59 < 8 → AEF7, the attract demo's
  kick scripts), split out as the card allowed; it depends on the deferred demo E3.3.e.1.e.

## Confirmed (ROM)
- ACBD: AE9B, ACF8, far $17 (04:B4B2 = `ClassicInputDispatcher.Route`), far $1C (the kick, as in sub 9), far $14,
  AE7C; Start/Select → $058B := 0, sound $33, $58 := 2, $59 := 0; the demo timer → $59 := 4; both then D047,
  $05B3 := 4, D062, AE3D. On sub A the timer cannot run out: ACF8 sets $0589 := $80 every frame before AE7C.
- AE9B: 18 tiles from 02:AEE5 to $22C6 and one tile $DA to $22AD (both blank when $0300 bit 2 is set: the blink).
- ACF8 (sub A): EC8F over the three-entry table 02:AD11 = AD17, AD28, AD3B by $95 (EC8F leaves the handler in
  $0C/$0D); a larger $95 would read code bytes as addresses (throws in Core).
  AD17: pads masked, next state once player 0 is on screen 0 at X ≥ $20. AD28: next state on any pad bit, or at
  X ≥ $70 with movement 1. AD3B: player 0 clamped to $20..$E0 (movement $21 → 1 at the edge); an uncarried ball
  ($0492 bit 6 clear) on screen 0 below X 8 or on another screen gets movement 6 with speed +2 (left of screen 0 /
  below 8) or −2 (right), $043A = 2, $0448 = $80.

## Tests
- `SubScreenAMatchesRom`: 2000 ROM calls, 6916 NMIs; states from Core (sub 8 setup, sub 9 until done, 0..300 sub A
  frames without Start), a third with randomised $95 / player and ball positions / carry flag; 15 paths asserted
  (three states, AD28's key / X $70 / running, AD3B's two edges, carried, ball on screen / left / right of / left of
  screen 0, Start → menus, wait).
- `SubScreen7IsNotPortedHere` (sub 7 and $95 > 2 throw).
- Full solution: Core 427/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Handoff
- E3.3.e.1.o (integration): the title's Start path ends with $58 = 2, $59 = 0 (the menus, 05:8055).
- E3.3.e.1.p (deferred with the demo).
