---
id: E4.2.d
title: Mid-frame raster events and the HUD split scanline
status: done
estimate: 60m
depends: E4.2.c
scope: src/Game.Presentation/Ppu/ScanlineRenderer.cs; src/Game.Presentation/Ppu/PpuState.cs; src/Game.Presentation/Port/PpuBus.cs; tests/Game.Presentation.Tests/Ppu/ScanlineRendererTests.cs; tasks/E4-unity-client/E4.2-software-ppu/d-hud-split/
owner:
needs: rom, mesen
---

# E4.2.d HUD split

E4.1 found one mid-frame change per field frame: the MMC3 IRQ (latch `$B8`) handler 07:FCD9 rewrites
scroll, PPUCTRL, v (`$2006` `$2AE0` or `$2A00`) and CHR R0/R1 (research/notes/PRESENTATION.md). Render
by scanline with register changes between lines; find from Mesen (dump of a match frame with the
scanline/dot of the IRQ writes, E4.2.c's script) on which line the new v takes effect and whether the
line of the write is partially drawn; require pixel equality for the whole frame.
