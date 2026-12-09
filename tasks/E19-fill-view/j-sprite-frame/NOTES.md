# E19.j notes: the fill frame made of the characters' sprites

Developer, 2026-12-09: "the frame is made of the characters' sprites".

## Files
- `godot/Scripts/Video/SpriteFrameArt.cs` (new): builds one 192 × 64 tile in memory from the pack's T358 image
  (`T358SpriteImage`).
  - 8 × 2 cells of 24 × 32. The two sides alternate, side 0 faces right and side 1 left. Characters 0-5 rotate. The
    second row is offset by half a cell. Figures wrap across the tile edge, so the tiling has no seam.
  - Poses (T358 player frame ids, picked by eye from a sheet of all 256 ids): `$00` stand, `$01` and `$07` run, `$0C`
    run, `$39` jump with arms up, `$E1` and `$E2` cheer.
  - Colours: stage `$31/$32` (slots 1-2), the kit slots 3-6 given by the caller, the character's own colours (slots
    7-11), as `MenuSprites` does. Every colour is mixed 55 % with the background `#161C24`, so the frame stays behind the
    game.
- `godot/Scripts/Video/FillFrame.cs`: `Tile` (the image now tiled) and `SetTile(Image)`; the placeholder stays the
  starting tile.
- `godot/Scripts/Loop/MatchRunner.cs`: `FrameArt(field)`.
  - It takes the teams of the two sides from RAM `$052C` (`SpritePalettes.TeamOf`) and the kit colours from this
    frame's colour rows of player objects 0 and 1 (slots 3-6 of `_colours`). These are exactly the colours the field
    shows, match kits and the clash rule included (E20.d).
  - The tile is built when these 26 bytes stay the same for 30 field frames (the kickoff fade passes first), and again
    if they change later.
  - Until then the frame is hidden (black around the picture, as on non-field frames).
  - Log: `Fill frame: …` (smoke: `KUNIO SMOKE FRAME …`).
  - With `KUNIO_SCREENSHOTS`, `e19j-frame-<canvas>.png` is saved when the tile is built.
  - The E19.h preview (`e19h-fill-…`) uses the current tile.

Nothing derived from the ROM is written to the repo; the tile exists only in memory.

## Findings
- **Confirmed (smoke logs):** a new-menus match (team 0 against itself) gives side 0 `#FFFEFF` and side 1 `#9F9E9F`.
  This is the E20.d darkened guest kit, and the frame shows the same kits as the field.
- **Original menus (`-Play` from power-on):** T358's players are not drawn there (`HasExtraColours` false), so the
  frame stays the brick placeholder.
  - I tried taking the kit from the PPU sprite palette by table 04:`$83BC`. It gave palette 2 (white, `$30`) for side
    1, while the field showed `$19` (palette 3). So the side → palette mapping is not understood, and I left this
    case out instead of guessing.
- `KitClash.PaletteColour` (07:`$D1B7`) gives `$30` (white) for all 14 teams. It is not a usable "team colour" for the
  frame. This matches the open E20.a hypothesis about the default shirt colour.

## Hypotheses / open
- The poses, the 55 % brightness and the density are this project's choices. Ask the developer whether they want
  fewer or brighter figures.
- The original-menus case: a sprite frame needs the side → sprite palette mapping (see above).

## Tests
- `./scripts/Test-GodotClient.ps1 -Play -SameTeam -Skip 3000 -Autoplay -Screen fill -Window <size>`:
  - `KUNIO SMOKE OK`, `VIDEO ok`;
  - `KUNIO SMOKE FRAME sprites 192x64, teams 0 #FFFEFF, 0 #9F9E9F` at 1024x768 and 800x600.
  - At 5120x1440 the 3 s window showed the half-time score screen (`picture=256x234`). The frame is correctly hidden
    there, so no tile was built in that run.
- `-Play -Skip 3000 -Autoplay -Screen fill` at 5120x1440, 1024x768, 800x600: `KUNIO SMOKE OK`, `VIDEO ok`, canvases
  854x240 / 512x384 / 800x600, the placeholder frame.
- Screenshots (not committed): `artifacts/e19j/e19j-frame-512x384.png`, `artifacts/e19j/e19j-frame-800x600.png`.
  - The sheet of all player frames of team 0: `artifacts/e19j/t358-player-frames-team0.png`.

## Handoff
- E20.g next (kit clash blocks the start). The frame follows any kit change by itself.
