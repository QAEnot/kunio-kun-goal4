# E40.c — PNG stadium objects

## Changes
- Game.Content/Packs/StadiumObject.cs embeds a palette-indexed picture as object kind 4.
  Its immutable source survives moving, scaling, replacement, duplication, undo and save.
  Transparent pixels leave the lower objects and paint unchanged. Nearest-neighbour sampling
  always starts from the imported size. StadiumFile.cs accepts up to 34 MiB for a stadium
  to cover all 64 possible full-map pictures in base64. Existing selection limits are unchanged.
- Godot TeamEditor/StadiumEditor.Png.cs shares decoding between full-layer and object import.
  StadiumEditor.Objects.cs and StadiumCanvas.cs add PNG controls, proportional handle resizing,
  1:1 restore, replace and small-object handle placement. StadiumEditor.cs tests save/reload.
- StadiumObjectTests.cs and docs/CONTENT_PACKS.md §3.8.1 cover data compatibility and use.

## Evidence and limits
- Stored files need no source path. Import accepts PNG up to 4 MiB and 4096 pixels per side,
  snaps to the system palette and treats alpha below 128 as transparent. Oversized pictures
  are fitted to the map. A fully transparent source is rejected. Unchecked aspect lock allows
  unconstrained handles. The size fields always allow independent dimensions.
- These are editor limits. The existing renderer protects the scoreboard and draws players
  over decorations. No simulation or protocol changes. Old stadiums remain readable. E40.b and
  older applications cannot load a design containing kind 4.
- The smoke uses a generated transparent test pattern and programmatic mouse events. No manual
  desktop file-picker session. No source artwork, test pictures or exports are tracked.

## Verification
- 14 tests matching Stadium passed. All 212 Game.Content.Tests passed with no skips.
- Godot smoke passed in the worktree and exported Windows client (artifacts/E40c-build/kunio-stadium).
  It imported a 16 × 12 PNG, cleared the input buffer, dragged and resized, replaced and undid,
  duplicated, saved and read the resulting design, compared the preview and checked an imported
  pixel in the wide half-time frame. Inspected artifacts/E40c/stadium-break.png.
- Follow-up option for reusing a logo across designs is a library of imported pictures.
