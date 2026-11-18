---
id: E4.3.a
title: CPU-side PPU/MMC3 register interface for ported code
status: done
estimate: 45m
depends: E4.2.a
scope: src/Game.Presentation/Port/PpuBus.cs; tests/Game.Presentation.Tests/Port/PpuBusTests.cs; tasks/E4-unity-client/E4.3-presentation-port/a-ppu-bus/
owner:
needs: 
---

# E4.3.a CPU-side PPU/MMC3 register interface for ported code

`PpuBus` over `PpuState`: `$2000` (PPUCTRL, loopy t name-table bits), `$2001`, `$2002` read (clears w),
`$2003/$2004`, `$2005` x2 and `$2006` x2 (loopy t/v/x/w), `$2007` read/write with the PPUCTRL increment
and the buffered read, `$4014` OAM DMA from a RAM page, MMC3 `$8000/$8001` (CHR R0..R5; PRG writes
ignored), `$A000` mirroring, `$C000/$C001/$E000/$E001` (IRQ latch/reload/enable, recorded only).
A write can be tagged with a scanline (raster event) for the IRQ split. See research/notes/PRESENTATION.md.
Tests: loopy register sequences from the NESdev wiki examples, increment modes, palette mirrors.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
