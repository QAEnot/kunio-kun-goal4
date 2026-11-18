---
id: E4.2.c
title: Compare rendered frames with Mesen
status: done
estimate: 60m
depends: E4.2.a, E4.2.b
scope: research/mesen/ppu_dump.lua; tests/Game.Presentation.Tests/MesenFrameTests.cs; scripts/Invoke-PpuDump.ps1; src/Game.Presentation/Ppu/SpriteRenderer.cs; tasks/E4-unity-client/E4.2-software-ppu/c-mesen-frames/
owner:
needs: rom, mesen
---

# E4.2.c Frame comparison

A Mesen Lua script that dumps PPU state (VRAM, palette, OAM, registers, CHR banks) and the screen for chosen frames of the existing captures; a test that renders the dumped state and requires pixel equality with the Mesen screen. Dumps stay private in `research/traces/`.
