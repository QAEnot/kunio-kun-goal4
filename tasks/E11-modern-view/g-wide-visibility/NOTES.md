# E11.g notes: wide visibility rule

## Files
- `src/Game.Core/Modern/WideView.cs` (new): `ClassicViewRule` (Classic | Wide), `WideView` (width 416, margin 80,
  `Left(camera) = clamp(camera − 80, 0, 608)`, `Contains`).
- `src/Game.Core/ClassicPadPoll.cs`: `ClassicStepState.ViewRule`, `FootprintPages[4]`, the thread-static step scope
  (`Current`, `CurrentRule`, `Enter`).
- `src/Game.Core/ClassicMatchStep.cs`: `Run` enters the scope; far $14 gets the rule.
- `src/Game.Core/ClassicSpriteVisibility.cs`: `Update(ram, rule)`; under Wide the horizontal test is
  `WideView.Contains(camera copy $F0/$F1, object X)`.
- `src/Game.Core/ClassicMarkers.cs`: 07:CC4A follow test uses the wide view under Wide.
- `src/Game.Core/ClassicTerrain.cs`: 07:D7FA records the object's page ($0327+X) per footprint slot.
- `src/Game.Core/ClassicMatch.cs`: `ViewRule`; snapshot flags bit 1 = Wide; the hash covers the flags whenever one
  is set; unknown flag bits are rejected; a bare RAM load keeps the rule.
- `tests/Game.Core.Tests/Modern/WideVisibilityTests.cs` (new, 15 tests).

## Decisions per reader (confirmed by the code)
| Reader | Reads | Under Wide |
|---|---|---|
| far $14 04:B204 cull | screen X 8..$FF | X inside the 16:9 view; vertical test and 8-bit $03AF unchanged |
| 06:B3AA contact, 06:977B/06:A02A surface, 03:B043 AI, `ClassicBallPass`, 07:D7FA footprints | `$D9` flags | follow the flags, no change needed |
| 07:CC4A markers | X − camera copy, high byte 0 and ≥ 8 | X inside the view; the Y window and the overview (07:CC9C) unchanged |
| 06:BCF6 `CameraGoalSide` | camera `$EC/$ED` near the field ends | unchanged: camera position, not visibility |
| `ClassicStorm` | weather X − camera | E11.h (weather) |
| Half-time and results screens (direct `Update(ram)`) | — | Classic: these menus are replaced by the new UI (E14.g) |

07:EB8C does not test visibility itself (the list is culled by far $14), so the list under Wide holds every object
in the view.

The footprint queue address keeps only the column inside a 32-column name table, so the page is recorded in
`ClassicStepState.FootprintPages` (output of the step, rewritten with each queued footprint; not RAM and not in the
snapshot, because the queue is consumed in the same frame).

## Tests
- `dotnet test Kunio.sln -c Release`: Core 519 (+15), Presentation 136, Oracle 82, Content 39, Audio 51; 0 failed.
  All oracle tests run under Classic and are unchanged.
- Random-pad matches, 4000 steps, wet field 0x50 (play steps only, score sub-screens excluded):
  | ground | Classic: margin-visible / margin footprints | Wide |
  |---|---|---|
  | 0 | 0 / 0 | 2422 / 0 |
  | 1 | 0 / 0 | 2104 / 378 |
  | 2 | 0 / 0 | 1771 / 137 |
  Under Wide the ground 1 match diverges from Classic (3802 vs 3822 play steps), as expected for a gameplay rule.
- Wide save/load mid-match gives the same hash after 2000 more steps.

## Hypotheses / open
- The test reads the camera copy after the step; at set pieces 07:C80B nudges it, so the test counts the margin
  with 16 px tolerance. Cull itself uses the copy of its own moment.
- The classic OAM builder (`Port/ClassicSpriteOam`) draws a Wide match wrongly for objects in the margins (8-bit
  $03AF wraps). The client keeps Classic until E11.c/E11.d/E11.e; a 4:3 view of a Wide match must use the new
  sprite layer with a 256 px window.

## Handoff
E11.b (field layer, uses `FootprintPages`), E11.c (sprite layer from Core's list), E11.h (weather).
