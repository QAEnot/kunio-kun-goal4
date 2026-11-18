# E4.2.a Notes

## Files
- `src/Game.Presentation/Ppu/PpuState.cs` — VRAM 2 KiB with vertical/horizontal mirroring, palette RAM
  with the $3F10/14/18/1C aliases and greyscale, OAM, PPUCTRL/PPUMASK, loopy v/t/x/w, MMC3 CHR mapping
  (R0/R1 2 KiB, R2..R5 1 KiB, bank-select bit 7 inversion); `BeginFrame` (v := t on the pre-render
  line) and `EndLine` (increment Y at dot 256, copy horizontal t at dot 257), both only with rendering on.
- `src/Game.Presentation/Ppu/BackgroundRenderer.cs` — one scanline from v / fine x: tile, attribute
  quadrant, pattern table (PPUCTRL bit 4), coarse-X wrap into the next name table, left-8 clip.
- `src/Game.Presentation/Ppu/PpuFrame.cs` — 256×240 colour indices plus a background-opaque mask
  (outside the card's scope list: the renderers share it; E4.2.b uses the mask for priority).

## Design
Rendering is per scanline so mid-frame register changes (the HUD split, E4.2.d) are applied between
`RenderLine` calls, as the loopy model does at line granularity. Within-line effects (the dot of a
`$2006` write) are left to E4.2.d.

## Not modelled
- Colour emphasis (PPUMASK bits 5-7) is not applied to the indices; the RGB conversion can use it.
- Rendering off with v in palette RAM (shows that colour on hardware): the game does not draw then.

## Tests
- `tests/Game.Presentation.Tests/Ppu/BackgroundTests.cs`: plane decode, attribute quadrants, fine-X and
  name-table wrap, vertical increment (29 toggles, 31 does not), frame start from t, mirroring, MMC3
  mapping and inversion, palette aliases, left clip, greyscale, background off. 14 passed in total.
