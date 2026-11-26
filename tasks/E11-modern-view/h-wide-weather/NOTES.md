# E11.h notes: weather over the whole 16:9 view

## Files
- `src/Game.Presentation/Modern/WideWeather.cs` (new): the weather sprites of the modern view; a second
  precipitation set run by the ROM routines on a RAM copy.
- `src/Game.Presentation/ClassicPresentation.cs`: `Weather`. The view takes the weather parts from it. At each full
  NMI the wind is captured, and under Wide the second set is advanced.
- `tests/Game.Presentation.Tests/Modern/WideWeatherTests.cs` (new, 5 cases).

**Deviation from the card:** the work is in the presentation, not Core. The particle bytes ($0100-$012F, $013F) and
the visibility outputs of 01:BBCB ($00E6, $03AC) are read only by the weather routines and the OAM (grep over
`src/`). So the wide weather does not change the simulation, the snapshot or the hash.

## Confirmed findings (ROM code, ported in `src/Game.Core/Weather/`)
| $0466 | Routine | What | Placement |
|---|---|---|---|
| 1 | 07:D993 | lightning | around the storm offset $013D at start, chained; screen space |
| 2 | 07:D891 | rain (tiles $73/$74/$76 by the wind $0140) | screen space, 12 particles |
| 3 | 07:DB78 | tornado debris | around object 13 ($013D/$013E from 01:BBCB) |
| 4 | 07:DA81 | rain/snow (tile 7, wind $0140/$0141) | screen space, 12 particles |
| 5/6 | 07:DCB1 | short effect from ROM tables (set by 06:BD53) | screen space, from camera Y |

- **D8F4 and DAE3 add $80 to X every frame**, so 12 sprites show 24 drops alternating at 30 Hz (an original
  flicker). The modern view draws both positions every frame (also in 4:3).
- **D955 and DB3F stop writing at the OAM slots 04:8031 left free ($05E3)**: in crowded frames the original shows
  fewer drops. The modern view draws all particles (up to `$03AC`).
- **01:BBCB shows tornado particles only while object 13 is inside the 256 px window** ($03AC = 0 otherwise),
  and `$013D` keeps only the low byte of its screen X. The wide view uses the 16-bit X and the 16:9 view.
- **The wind for the rain tiles** is the one at the NMI. It changes in the next step before the tiles are shown,
  so the presentation captures it at the NMI.

## Tests
- `dotnet test Kunio.sln -c Release`: Presentation 150 (+5), Core 519, Oracle 82, Content 39, Audio 51; 0 failed.
- `PrecipitationCoversTheViewWithTheOriginalDensity`, rain 1-4, Wide, 2000 steps each. Every weather sprite the
  original wrote to OAM is among the parts; drops per pixel, centre vs margins:
  | rain | effects seen | frames | OAM drops matched | centre | margins |
  |---|---|---|---|---|---|
  | 1 | 2, 4 | 3201 | 17 909 | 0.0436 | 0.0439 |
  | 2 | 2, 4 | 3220 | 28 904 | 0.0699 | 0.0700 |
  | 3 | 2 | 2524 | 30 372 | 0.0938 | 0.0939 |
  | 4 | 2, 4 | 2040 | 20 546 | 0.0784 | 0.0784 |
- `TornadoInTheMarginIsDrawnAroundItsObject`: a tornado 44 px right of the original window is drawn around its
  object under Wide; 4:3 keeps the OAM.

## Hypotheses / open
- The second set's start (effect 2: half a screen in X and six particles in phase; effect 4: other RNG bytes) is a
  choice, not ROM data. It looks like the same rain because the same routine moves it.
- Lightning (1) and effect 5/6 stay screen effects near the original window; to look at in E11.d.

## Handoff
E11.d: compose `ViewPixels` (field + sprites + weather) and the HUD into the 416 × 234 canvas.
