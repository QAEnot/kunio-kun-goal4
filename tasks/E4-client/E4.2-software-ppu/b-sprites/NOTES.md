# E4.2.b Notes

## Files
- `src/Game.Presentation/Ppu/SpriteRenderer.cs` — per-scanline sprites over the rendered background.
- `tests/Game.Presentation.Tests/Ppu/SpriteTests.cs` — 6 tests.

## Behaviour (NESdev PPU reference; to be confirmed against Mesen in E4.2.c)
- OAM Y is the line above the sprite: lines Y+1..Y+height; no sprites on line 0.
- First eight in-range entries in OAM order only.
- 8×16: tile bit 0 = table, tile & $FE top half, vertical flip over 16 rows.
- Priority: the first opaque sprite pixel in OAM order claims the pixel; when it is behind the
  background and the background is opaque, the background shows even if a later sprite is in front.
- PPUMASK bit 2 left clip; no wrap past x = 255.
- Sprite-0 hit and overflow are not produced (E4.1: never read).

## Not modelled
- Sprite evaluation and pattern fetches happen on the previous line with that line's PPUCTRL; here
  the line's own PPUCTRL is used. It matters only if PPUCTRL bits 3/5 change between lines (the HUD
  split changes only bits 0/1), so no effect on this game is expected.

## Tests
- `dotnet test tests/Game.Presentation.Tests -c Release`: 20 passed.
