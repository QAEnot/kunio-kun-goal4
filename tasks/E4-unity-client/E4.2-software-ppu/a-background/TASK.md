---
id: E4.2.a
title: PPU state model and background rendering
status: todo
estimate: 60m
depends: 
scope: src/Game.Presentation/Ppu/PpuState.cs; src/Game.Presentation/Ppu/BackgroundRenderer.cs; tests/Game.Presentation.Tests/Ppu/BackgroundTests.cs; tasks/E4-unity-client/E4.2-software-ppu/a-background/
owner:
needs: 
---

# E4.2.a Background

PpuState (VRAM 2 KiB + mirroring, palette RAM, OAM, registers, CHR source through MMC3 R0..R5) and background rendering with fine/coarse scroll and attributes. Tests with synthetic CHR/name tables.
