# E11.b notes: whole-field background layer

## Files
- `src/Game.Presentation/Modern/FieldLayer.cs` (new): 128 × 46 tiles (1024 × 368 px) with palettes; `Load` and
  `UpdateMap` from the field map; `Write` by writer; `EnterView`; `Render(ppu, x, y, w, h, colours, opaque)`.
- `src/Game.Presentation/Port/PpuBus.cs`: `NameTableSource` (Other, FullUpload, Stream, Footprint), `Source`,
  `SourceIndex`, `NameTableWritten`. Outside the card's scope, but needed: the layer has to know who writes.
- Ports tag their writes: `ClassicFieldNameTables` (E3D9, FullUpload), `ClassicFieldColumns` (F0CE, Stream),
  `ClassicVramUpload.Frame2` (F382 footprints, slot in `SourceIndex`).
- `src/Game.Presentation/ClassicPresentation.cs`: `Field`, `FieldPixels`, `FieldOpaque`, `FieldViewX/Y`,
  `FieldViewWidth` (256, or 416 under `ClassicViewRule.Wide`), `FieldViewRendered`. The layer is reloaded after
  E3D9, its map is refreshed before DE47, and the view is rendered at every frame of play, at frame start.
- `src/Game.Presentation/Ppu/PpuState.cs` + `ScanlineRenderer.cs`: `ShowSprites` (tests of the background alone).
- `tests/Game.Presentation.Tests/Modern/FieldLayerTests.cs` (new): 5 fields × 3000 steps, and the Wide footprint test.

## Confirmed findings
- **Map layout** as in MODERN_VIEW.md §1; attributes: a page holds 8 bytes per attribute row (E538), 8 rows on top
  and 4 at the bottom. Page `p` uses the puddle variant when bit `p` of `$05F1` is set.
- **`$05F1` changes during a match** without a full upload. The stream builds new columns from the current variant,
  so the layer rebuilds its map when `$05F3/$05E5/$05F1` change (before DE47). Without this, row 3 was wrong.
- **Original artefacts that the layer does not copy** (the layer shows the true field):
  1. *Rows 0-3 are never streamed.* DE47 sets `$058D = $80 + column`, so the column buffer starts at row 4 and
     holds 26 tiles (rows 4-29). Rows 0-3 (the fence and adverts) keep the copy E3D9 uploaded for the kickoff
     window, repeated every 32 columns. Row 3 differs between pages, so the console shows the wrong fence pattern
     away from the kickoff window. **The layer shows the map: an original limit removed. Needs the developer's
     agreement.**
  2. *32-column name table.* The partly visible 33rd column repeats the first one, and the attribute byte of the
     partly visible ninth 32 px block is the first block's (the stream overwrites the left column with the
     entering right one under the 8 px left mask).
  3. *After a score sub-screen* the camera jumps and some name-table columns still hold that screen's tiles until
     the stream rewrites them (frames of `$59 = 0`).
- **Masked left column.** Under Classic the leftmost 8 px count as off view: the console's stream overwrites that
  name-table column, so a footprint there disappears; the layer resets it to the map in the same way. Under Wide
  the whole 416 px count.
- **Footprints are written by a later NMI** than the step that queued them (the object may have moved 1-2
  columns). The page comes from `ClassicStepState.FootprintPages`, so footprints in the Wide margins land in their
  real column.
- The score sub-screens (`$59 = 5` or ≥ 8) draw their own pictures: no field view is rendered there.

## Tests
- `dotnet test Kunio.sln -c Release`: Presentation 142 (+6), Core 519, Oracle 82, Content 39, Audio 51; 0 failed.
- `ClassicWindowEqualsThePpuBackground`, 3000 random-pad steps per field, classic window x 8..255, field lines 0..183:
  | field/ground/wet/rain | frames | compared pixels | differing | 33rd column | rows 0-3 | stale after score |
  |---|---|---|---|---|---|---|
  | 0/0/00/0 | 8301 | 365 977 725 | 0 | 6 876 816 | 5 936 691 | 18 402 |
  | 0/1/50/2 | 8010 | 355 133 568 | 0 | 8 156 352 | 2 222 400 | 22 170 |
  | 1/2/40/0 | 8242 | 368 071 603 | 0 | 7 444 824 | 582 517 | 14 190 |
  | 2/1/10/4 | 8303 | 370 260 080 | 0 | 8 488 656 | 133 760 | 16 440 |
  | 3/0/50/1 | 8183 | 362 974 904 | 0 | 7 863 240 | 2 568 512 | 7 116 |

  In the attribute-alias zone (x ≥ 256 − camera mod 32) only the pattern (opaque or not) is compared. A "stale"
  pixel must show a non-map tile on the console and the map tile in the layer.
- `WideFootprintsLandUnderThePlayers` (mud, Wide, 3000 steps): 8189 views of 416 px at `WideView.Left`, 508
  footprints, 61 in the margins, 0 misplaced.

## Hypotheses / open
- Rows 0-3: the map content for pages never seen in the original (row 3 of pages 2-3) is taken as designed. To
  check by eye in E11.d.
- Under Wide the classic VRAM receives margin footprints at aliased columns, so the classic frame is wrong under
  Wide. The client must draw the layer (E11.d).
- Attribute writes by Other writers are mapped through the camera window in 32 px blocks; none occurred in play in
  these runs.

## Handoff
E11.c (sprite layer), then E11.h, E11.d (compose `FieldPixels` with sprites into the 416 × 234 canvas).
