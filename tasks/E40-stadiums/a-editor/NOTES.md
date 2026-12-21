# E40.a — Stadium editor

## Changes

- Game.Content/Packs/StadiumFile.cs adds local v1 designs, validation, atomic file replacement,
  home-team and global selection with fallback. Unreadable files are reported and skipped.
- Game.Presentation/Modern adds StadiumPreview and StadiumSkin. ClassicPresentation, FieldLayer,
  ScanlineRenderer, StadiumArt and ModernView apply local colours before sprites. The ink never
  changes the live tile IDs, sprite priority, collision map, goal geometry or packet layout.
- Godot TeamEditorView now hosts StadiumEditor, StadiumCanvas and transparent PNG layer I/O.
  Added a temporary-mod check to RomPicker. StadiumChoice connects the new settings row,
  team selection, music, reset, offline match and local network view. See docs/CONTENT_PACKS.md §3.8.1.
- Tests in Game.Content.Tests/StadiumLibraryTests and Game.Presentation.Tests/Modern/StadiumSkinTests.

## Confirmed locally

- The field map is 1024 × 368. A single bank produced a broken right goal. Rendering the halves with
  the two R1 values selected in ClassicBackgroundBank (07:DE0B) fixed both goals and corners.
- The other background covers 512 × 240. A private instance of ClassicPresentation enters the
  half-time sequence via ClassicMatchFlow sub-screen 7 after kickoff. The first frame can still
  contain the pitch palette. Wait for black backdrop and lit white before capturing. Verified on
  grass, ground and sand. Keep the rectangle [288,480) × [32,144) for the scoreboard and supports.
- Local classic pack observations at full brightness give crowd shirt index 0x2B and board 0x12.
  These are visual conventions for the shipped art. Other palettes may need different colour roles.
  A replacement pack with different tile layouts has not been evaluated. The preview is dry and static.
- Stadium assignments are local. Only the editable, confirmed match settings affect gameplay.
  Manual music selection wins over home team, then stadium, then general preferences. Network
  music remains with the captains. No change to career, packs, protocol 11, Core or server code.

## Checks

- Game.Presentation.Tests Stadium|FieldLayerTests|GoalFieldTiles passed 18, one opt-in probe skipped.
  Re-ran the skipped GoalFieldTiles test with KUNIO_SLOW_PROBES=1, passed in 2m30s.
  Game.Content.Tests Stadium passed all 5. Total 24 distinct tests passed.

- Release builds, new unit tests for invalid files, assignments, protected area, fade, preview and
  identical RAM and field opacity with different composed pixels for Classic, Wide and Fill.
- Godot headless flow completed 2–6 through goal, half time, second half and results. The editor
  smoke saves to a temporary mod library, reloads and checks defaults, drawing, undo/redo and PNG.
- Network smoke completed with 164 equal hashes, 442 rollbacks, break and spectator checks and
  zero differing audio frames. It uses its own temporary mods directory.
- Windows export in artifacts/E40-build/kunio-stadium. Exported Kunio.exe passed the headless pack
  check including editor, music, match settings and career. Local preview shots in artifacts/E40a.
  No interactive mouse or listening test. No test assets or binaries added to the repository.

## Follow-up

Consider resizable, movable logo and advertising stamps on the existing paint layers.
