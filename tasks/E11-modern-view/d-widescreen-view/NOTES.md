# E11.d notes: the 16:9 and 4:3 frames

## Files
- `src/Game.Presentation/Modern/ModernView.cs` (new): `Width/Height(rule)`, `Compose(presentation, frame, canvas)`.
- `tests/Game.Presentation.Tests/Modern/ModernViewTests.cs` (new, 4 cases; with `KUNIO_SCREENSHOTS` set it also
  writes PNGs).
- `tests/Game.Presentation.Tests/StartScreenshots.cs`: `SavePng` for any size.

## The frame (decided)
- **16:9 (`ClassicViewRule.Wide`): 416 × 234**, one canvas pixel = one NES pixel, so the sprites keep their size.
  - Lines 0-183: the field view at `WideView.Left` (field, all sprites, weather; E11.b/c/h).
  - Lines 184-233: the HUD panel. Until E14.f it holds the classic status bar (console frame lines 184-233)
    centred, with the sides in the backdrop colour. The screenshots show the whole status-bar box.
  - Screens without a field view (title, menus, score sub-screens `$59 = 5` or ≥ 8): the console frame,
    pillarboxed (x 80-335, frame lines 3-236).
- **4:3 (`Classic`): 256 × 240.** Field lines from the same layers through the original window, so there is no
  flicker and no sprite limit in 4:3 either; the other lines and screens are the console frame.
- The view X is `WideView.Left($EC)`, the window Core uses for visibility (E11.g), so what is drawn is what counts
  as visible.

## Confirmed by eye (screenshots in `artifacts/e11d/`, not committed)
- The wide field shows the goal and the field end on the right with the field data (no border needed: the view is
  clamped to 0..608).
- The score sub-screen (Italy 2, Technōs board) looks right pillarboxed.
- The red dotted streaks near players in the rain run are game sprites: the same frame in 4:3 has them.

## Tests
- `dotnet test Kunio.sln -c Release`: Presentation 154 (+4), Core 519, Oracle 82, Content 39, Audio 51; 0 failed.
- `ComposesFieldHudAndOtherScreens`, 2500 steps each. In every frame, the field lines equal `ViewPixels`, the HUD
  lines carry the console's status bar, and other screens are the pillarboxed console frame.
  | case | field frames | other frames |
  |---|---|---|
  | Wide, dry | 6710 | 673 |
  | Wide, rain 2 | 6995 | 515 |
  | Classic, dry | 6710 | 673 |
  | Classic, rain 2 | as above, rule Classic |

## Hypotheses / open
- Lines 234-239 of the classic status bar are dropped in 16:9; they hold only the box's background in the
  screenshots. The new HUD (E14.f) replaces the panel anyway.
- The card's "the 256 px centre equals the 4:3 view" cannot hold literally: Wide is a different simulation (E11.g).
  The 4:3 equality is covered by E11.b/E11.c (the classic window against the PPU).
- Lightning and effect 5/6 were not on the screenshots of these runs.

## Handoff
E11.e: client setting 4:3 / 16:9. The client takes `ModernView.Compose` output in the frame callback of
`PpuFrameSource` (the queue must copy the canvas, not `frame.Pixels`), sizes its texture by
`ModernView.Width/Height`, and sets `StepState.ViewRule` when a match starts (a match setting, E13.a).
