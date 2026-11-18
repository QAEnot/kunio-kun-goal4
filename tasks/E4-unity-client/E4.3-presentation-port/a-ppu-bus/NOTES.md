# E4.3.a Notes

## Files
- `src/Game.Presentation/Port/PpuBus.cs` — CPU-side registers over `PpuState`: $2000-$2007 (mirrored to
  $3FFF) with loopy t/v/x/w, buffered $2007 reads (palette reads direct, buffer filled from the name
  table underneath), $2003/$2004, OAM DMA from a page, MMC3 $8000/$8001 (CHR R0..R5), $A000 mirroring,
  IRQ latch/reload/enable recorded.
- `tests/Game.Presentation.Tests/Port/PpuBusTests.cs` — 5 tests incl. the NESdev wiki loopy example.

## Decisions
- No beam position in the bus: raster timing is applied by the caller (E4.2.c/E4.2.d decide at
  which scanline a mid-frame write takes effect).
- $2002 returns 0: the game only uses it to reset the latch (E4.1).
- CHR writes are ignored (CHR ROM).

## Tests
- `dotnet test tests/Game.Presentation.Tests -c Release`: 25 passed.
