# E19.h notes: decorative frame of the fill view (placeholder)

## Files
- `godot/Scripts/Video/FillFrame.cs` (new), a `TextureRect` that sits behind the match picture:
  - it tiles one image (`StretchMode.Tile`, nearest filter) over the whole fill canvas;
  - it is scaled by the canvas's k, so the frame's pixels line up with the game's;
  - `LoadTile()` reads `res://Assets/Frame/frame.png`, or makes the same placeholder in code if the file is missing;
  - `Preview(...)` builds a screenshot of the canvas with its frame.
- `godot/Assets/Frame/frame.png` (new, plus Godot's `.import`): our own 16 × 16 placeholder, dark bricks 8 lines high
  with rows offset by half a brick, made by a Python script. No ROM graphics.
- `godot/Scripts/Loop/MatchRunner.cs` (outside `scope:`):
  - under Fill, the texture is only the drawn rectangle (`TakenContent`); the frame node is added behind the picture;
  - `FillToRgb` converts only that rectangle; a new rectangle or canvas places the picture again;
  - `KUNIO SMOKE PPU … size=<canvas> picture=<rectangle>`;
  - with `KUNIO_MATCH_SHOTS`, each shot also saves `e19h-fill-<step>-<canvas>.png`.
- `godot/Scripts/Settings/VideoApplier.cs` (outside `scope:`):
  - `FillMeta` now holds the picture's `Rect2I` in canvas pixels;
  - `ApplyScreen` places the picture at that rectangle and the sibling `FillFrame` over the whole canvas.

## Decisions
- **A separate node, as the developer asked (2026-12-08).** The frame is drawn by Godot from one small texture. It is
  not converted to RGB or uploaded every frame. The uploaded picture shrinks to the drawn rectangle: at 800 × 600,
  640 × 306 instead of 800 × 600.
- **The tile is a file,** so the developer's art replaces it without code. Any PNG size works.
- **A frame that follows the team colours or the stadium** is not done: it waits for the developer's answer (card
  step 1).

## Tests
- `./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay -Screen fill`:
  - `KUNIO SMOKE OK`, `VIDEO ok`;
  - canvases 480x270, 854x240, 427x342;
  - `size=427x342 picture=427x306 nonblack=112813`. This is the same count as E19.i measured over the whole black-framed
    canvas, so the picture holds every coloured pixel.
- Screenshots in canvas pixels, checked by eye. The picture sits in place with the frame around it:
  - `e19h-fill-3030-854x240.png`: window 5120 × 1440, frame 107 px each side;
  - `e19h-fill-3030-512x384.png`: window 1024 × 768, 78 lines;
  - `e19h-fill-3030-800x600.png`: window 800 × 600, 80 px at the sides and 147 lines above and below.

  They were saved in the session scratchpad, not committed.

## Hypotheses / open
- Not seen in a real window yet (Godot draws the node; headless draws nothing). The screenshots are composed by
  `Preview`, the same geometry.
- An exported build must include `Assets/Frame/*.png` as a raw file: `FileAccess` reads the PNG, not the imported
  texture. Without it the placeholder made in code shows. Export settings are not part of this task.
- The developer accepts the look: pending.

## Handoff
- Art: replace `godot/Assets/Frame/frame.png` (any size; it is tiled at the game's pixel scale).
- E19 is complete except the developer's art and the checks in a real window.
