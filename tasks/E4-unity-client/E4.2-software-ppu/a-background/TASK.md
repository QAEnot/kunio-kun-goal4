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

From E4.1 (research/notes/PRESENTATION.md): both mirroring modes are used (`$A000` from the reset code
and the screen loader); the field frame changes v, PPUCTRL and CHR R0/R1 mid-frame (HUD split, E4.2.d),
so render by scanline ranges (`Render(state, firstLine, lastLine)`) from the loopy v/x state rather
than from a single scroll. Sprite-0 hit and sprite overflow are not read by the game.
