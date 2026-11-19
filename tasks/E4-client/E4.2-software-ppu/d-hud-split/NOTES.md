# E4.2.d Notes

## Files
- `src/Game.Presentation/Ppu/ScanlineRenderer.cs` — a frame rendered dot by dot (pre-render line
  -1 to 239), with a hook before every dot that applies the caller's register accesses.
  - Background: two-tile prefetch at dots 321-336, then 8-dot fetch groups (NT +2, AT +4, low +6,
    high +8, coarse X++), increment Y at dot 256, horizontal copy at 257, vertical copy at 280 of the
    pre-render line.
  - Pixels: pixel x is output at dot x+1, using the current fine X and PPUMASK.
  - Sprites: the next line is evaluated at dot 257.
- `src/Game.Presentation/Ppu/PpuState.cs` — the pending t→v copy (`PendingV`, `PendingVDots`,
  `AddressCopyDelay` = 3).
- `src/Game.Presentation/Port/PpuBus.cs` — the second `$2006` write schedules that copy; `$2007`
  accesses resolve it.
- `tests/Game.Presentation.Tests/Ppu/ScanlineRendererTests.cs`:
  - 6 random static frames equal the line-level reference (`BackgroundRenderer` + `SpriteRenderer`);
  - fine X written mid-line.

## Confirmed (Mesen dumps)
- During play (`$59` = 2, I clear) the HUD split happens every frame on line 184. On `$59` = 5 the
  IRQ is never taken. Timing is in research/notes/PRESENTATION.md.
- Three effects are needed for pixel equality, each found as a residual difference:
  - fine X takes effect mid-line: 8 to 65 pixels on line 184 without it;
  - the t→v copy is delayed: a write at dot 334 lands inside the prefetch;
  - CHR R1 changes inside the first fetch groups of line 185.
- The copy delay was calibrated: 1 dot fails (8 pixels), 2-4 dots pass, 3 is the NESdev value.

## Not modelled
- Exact dot inside a fetch group for CHR bank changes: the observed writes fall between groups.
- Sprite-0 hit, overflow, odd-frame skip: unused.

## Tests
- `dotnet test tests/Game.Presentation.Tests -c Release`: 33 passed, including 34 Mesen frames.
