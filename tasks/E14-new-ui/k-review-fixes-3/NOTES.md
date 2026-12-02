# E14.k notes

## Files changed
- `src/Game.Presentation/Modern/Hud.cs`:
  - a human's mark is only the number (white, black outline), centred on the player; the ball is drawn last;
  - line tiles: at least `LineExcess` (5) more pixels of the palette's lightest colour than the palette's most frequent tile, and a line
    neighbour (lone specks of the texture are not lines);
  - outlined digits and ASCII labels drawn from cached glyphs (no allocation a frame); `WarmUp` also runs the map's counting and colouring.
- `src/Game.Presentation/Modern/FieldLayer.cs`: `ShownTile`, `JunctionColumn/Row`; the cell (98, 20) with tile $8F is drawn as $8E mirrored.
- `tests/Game.Presentation.Tests/Modern/FieldReadabilityTests.cs` (new): markings on grass / earth / sand, dry and wet; junction = left one mirrored.
- `tests/Game.Presentation.Tests/Modern/HudTests.cs`: number-only mark, number inside the map at the top edge.
- `tests/Game.Presentation.Tests/Modern/FieldLayerTests.cs`: the junction cell is excluded from the comparison with the PPU.
- `godot/Scripts/Boot/RomPicker.cs`: the weather smoke prints the started match's ground bytes and saves a screenshot of it.

## Confirmed
- Why the markings were not visible on earth and sand: their palette 0 is (earth) $27 $37 $0F $17 / (sand) $37 $30 $0F $27, the bare
  ground is value 0 and the texture has 3-8 pixels of value 1 (the line colour) in every tile; the old "3 pixels" rule made every tile a
  line, so the map was the bright line colour everywhere. Measured value-1 counts: texture tiles $00/$04/$14/$16 0-8, line tiles 9-35
  (except $27 on wet earth: 4, lost).
- The square: tile $8F at column 98, row 20 (the right penalty line meets its arc); the left side has $8E at (29, 20). The field banks hold a
  framed square at $8F. $8E mirrored continues the neighbours exactly (line x 0-2 above, 2-4 below, the arc from the left in rows 5-7).
  Tile ids are the same on all surfaces.

## Not reproduced: grass -> earth with puddles
- `MatchStarter` with grass: `$05FB` = 00, `$05F2` = $40 for 676 seeds; the picture is green at humidity 0-100 % (wet grass gets light
  patches, still green); the client's weather smoke starts a grass match and its screenshot is grass (`artifacts/screens/e14k`).
  Asked the developer for the exact settings.

## Tests
- dotnet: Core 600 / 5 skipped, Presentation 174 / 5, Content 52, Oracle 87 / 1, Audio 51; 0 failed.
- Godot smoke `-Play -Skip 3000 -Autoplay`: all KUNIO SMOKE lines ok; `-Screen wide -Perf`: over8ms=0, max 5.2 ms.
