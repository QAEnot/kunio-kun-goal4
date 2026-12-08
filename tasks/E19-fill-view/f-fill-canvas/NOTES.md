# E19.f notes: fill canvas composition

## Files
- `src/Game.Presentation/Modern/ModernView.cs`: `FillScale(W, H)`, `FillCanvas(W, H)`, `Layout(cw, ch, rule)` →
  `FillLayout`, `DrawnOrigin(camX, camY, dw, dh)`, `Compose(presentation, frame, canvas, cw, ch, hud)`,
  `FrameIndex = 0xFF`, `HudBand = 50`. The 4:3 and 16:9 `Compose` are unchanged.
- `tests/Game.Presentation.Tests/Modern/FillCanvasTests.cs` (new, 21 cases).
- `Hud.cs` not changed: the band is rendered into a `dw`-wide buffer (the panel centres itself) and copied.

## Behaviour
- Fill: column `dw × (dh + 50)` centred; field cropped from the presentation's 640 × 256 area at `DrawnOrigin`
  (centred on camX + 128, camY + 92, clamped into the field data); HUD band under it; `FrameIndex` elsewhere.
  Screens without a field: the console frame pillarboxed 256 × 234 in the centre, frame around.
- Wide or Classic match in a fill canvas: the usual 416 × 234 or 256 × 240 frame centred (Classic in a 234-line
  canvas would lose its 3 top and bottom lines; the canvas is never below 234 so 240 fits only from 240 lines).
- Frame pixels are `0xFF`, not a NES colour: the client must paint them (E19.g placeholder, E19.h art).

## Tests
- Window table of E19.a §3: 13 windows, k, canvas, drawn field and frame all as designed.
- Drawn area inside R: 839 748 camera positions × sizes.
- `ComposesTheFillCanvas`, 900 steps, versus mode, rain 2: Fill 480×270, 854×240 (107 px frame each side), 800×600
  (column 640×306 at 80,147); field equals the area crop, HUD band equals `Hud.Render` at the column width, frame only
  outside the column; about 2633 field frames and 69 other screens each. Wide 416×234 and 854×240: equal to the
  16:9 `Compose`; Classic 480×270: equal to the 4:3 frame.
- `FillCanvas` 21 passed (1.2 min).

## Handoff (E19.g)
- `godot/Scripts/Video/PpuFrameSource.cs` sizes the texture from `ModernView.Width/Height(rule)`; under the Fill setting it
  must take `FillCanvas(window)` and call the new `Compose`, and map index `0xFF` to the frame colour.
