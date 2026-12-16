# Team art template (E7.g, 2026-12-10)

The drawing template of a custom team's graphics and the T358 data it maps to. Decision of the developer (2026-12-10): **T358 tiles**
(GRAPHICS_PACKS.md). Numbers from the classic pack's `graphics/t358-sprites.bin` (a scratch parser of bank $20, E7.g).

## What a team's art holds
- Per character (6): **heads**, 256 tiles of 8 x 8, 4 bits per pixel, T358 planar layout (32 bytes a tile, planes at +0, +8, +16,
  +24), 8 KiB; tile t of frame m is at head offset `((20:$9700[m] & 2) | t >> 6) * 2048 + (t & 63) * 32` (t < $80; `PlayerTile`).
  **Colours**: 5 RGB, palette slots 7-11 (1A:$8400/$8500 record).
- Per team: **emblem**, 56 x 56 colour slots 1-15 (every pixel opaque) and 13 RGB for slots 3-15 (slots 1/2 the stage black/white).
- Bodies (tiles from $80) are shared by every team; the kit (slots 3-6) is colours (`kits`).

## Frame survey (confirmed, bank $20)
- 148 player frames have a record; 136 of them have head pieces (without: $63, $66-$6F, $FF). 20:$9700[m] is 0 for 138 frames and 2
  for 10: the heads use both 4 KiB halves.
- The head pieces of all frames use **136 distinct tiles** of the 256; the others are never drawn.
- Piece extent over all frames: x -30..+40, y -47..+11 from the object position (pieces 8 x 8, at most 21 a frame). Records face
  right; pieces carry flips (attribute bit 6 X, bit 7 Y); later pieces are drawn on top.

## Template v2 (E27.b, 2026-12-15; what the editor exports)
Developer's review 2026-12-15: v1 repeats every frame for every character. v2 keeps one copy of the shared parts and per character only
its own pixels.
- **Head groups** (`TeamArtSheet.HeadGroups`): frames that draw the same head: the same head tiles (by `HeadOffset`), flips and offsets
  from the head's corner; a mirrored head (X flips toggled, offsets mirrored) joins its first frame's group. T358's image: 136 frames,
  36 compositions, **26 groups** (survey of E27). Every head pixel any frame draws is drawn by its group's first frame.
- **Drawn frame** (E27.o): the template draws each group's first frame, or, when that frame has no body (blank body tiles in
  every classic team, T358's `$26`), the first frame of the group with a body and the same head unmirrored (same pieces at the same
  offsets, so the same box): group {`$26`, `$27`} is drawn and labelled `$27`. Geometry and import are unchanged.
- Width 936 (13 cells of 72). **Shared block**: per group its first frame in a 72 x 64 cell as in v1, with the bodies (128 + s) and the
  first character's heads in locked preview indices **112 + s** (PLTE copies of character 1's), frame id at (2, 59). Not read on import.
- **Head rows**: per character (number in the row header, 6 px) one row of head cells: the group's first frame with **head pieces only**
  (no body hides a head pixel), cut from the corner of the head pieces' box (`HeadGroup.Box`), cell = largest head (24 x 24) + grid
  line left and on top + 7 px for the frame id. Indices 16c + s as in v1.
- **Emblem** block (64 high) at the bottom as in v1. T358's image: 936 x 384 px (v1 864 x 4672), PNG about 25 KB (v1 about 209 KB).
- Import: a sheet of v1's size is read as v1, else it must have v2's size. v2 is read by the same rules as v1 over the head-only cells,
  so it may be read over any baseline art; v1 only over the art it was exported from (ownership beside the bodies depends on it).

## Template v1 (E7.g; still imported)
- Width 864: 12 cells of 72 x 64 per row. Cell anchor (object position) at (32, 48) of the cell; column 0 and row 0 of a cell are
  the grid line; the frame id in a 3 x 5 digit font at (2, 59).
- Six character blocks of 12 rows (136 frames, ascending id), then the emblem block (one row 64 high, emblem at (4, 4)). Height
  6 x 768 + 64 = 4672.
- Palette indices: 0 transparent; **16c + s** a head pixel of character c (0-5) in slot s (1-15); **96 + s** an emblem pixel; **128 + s**
  a body pixel (locked, drawn for context in the default kit); 253 labels, 254 grid. PLTE 16c + 7..11 are the character's colours
  and 96 + 3..15 the emblem's (read back on import); the other PLTE entries are previews.

## Import rules
- A cell pixel belongs to the topmost piece whose baseline pixel is opaque there, else to the topmost piece covering it. Pixels of
  head pieces write that tile pixel (flips undone): index 16c + s → slot s, 0 → transparent; any other index is `BadIndex`. Body,
  grid and label pixels are ignored.
- A tile pixel drawn in several frames: copies equal to the previous art are ignored, changed copies must agree, else `Conflict`
  (character, tile, frames listed). So an artist can redraw one frame and the shared tiles follow everywhere.
- Colours: PLTE entries above; the emblem's pixels must be 96 + 1..15.
- The loader never reads the PNG: the editor compiles it into the `team-art` file (E7.u), so a mod is loaded the same way however
  it was drawn.

## Limits
- 15 colours per character (slots 1-15; slots 1-6 and 12-15 are stage, kit and group colours shared with everyone, so only 7-11 are
  the character's own), 136 drawable head tiles, the frames' fixed piece layout (a head cannot grow outside its pieces).
- Flicker and the 8-per-line limit do not exist in the remake's renderer.

## Leaves
E7.u (format, loader, renderer, PNG codec), E7.v (editor graphics tab).
