---
id: E3.6
title: Start, half-time and results screens drawn like the ROM and Mesen
status: done
estimate: 60m
depends: E3.3.f
scope: tests/Game.Presentation.Tests/PpuOracle.cs; tests/Game.Presentation.Tests/StartPpuOracleTests.cs; tests/Game.Presentation.Tests/EventPpuOracleTests.cs; tests/Game.Presentation.Tests/MesenStartScreensTests.cs; tests/Nes.Oracle/SubroutineRunner.cs; tests/Game.Core.Tests/Start/MainLoopOracle.cs; research/mesen/start_capture.lua; scripts/Invoke-StartCapture.ps1; src/Game.Core/Start/ClassicPowerOn.cs; src/Game.Presentation/ClassicPresentation.cs; research/RESEARCH_LOG.md; tasks/E3-match-start/E3.6-screens-check/
owner:
assignee: claude
needs: rom, traces
---

# E3.6 Start, half-time and results screens drawn like the ROM and Mesen

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The picture of the native start path, the half-time menus, the half-time break and the match end is checked against
the ROM (PPU state after every logic step) and, for the start path, against Mesen's screen pixel for pixel, sprites
included (developer's request after the sprite-bank fix, 2026-11-25).

## Context
The sprite-bank fix (merge 2b92530) added StartPpuOracleTests for three start routes. Open were (2) a pixel check with
sprites against Mesen and (3) the same ROM check on the half-time menus and results screens.

## Steps
1. `PpuOracle`: shared ROM-vs-presentation step check (VRAM, palette, CHR R0..R5, PPUCTRL, PPUMASK, CHR mode,
   mirroring, OAM buffer, RAM outside the interrupt domain).
2. `EventPpuOracleTests`: the private B5/E1.7.j captures `b5-half*`, `b5-halfmenu-*`, `b5-end-*` from their entry RAM
   with the recorded pads.
3. `start_capture.lua -Screens n`: Mesen's screen every n frames; `MesenStartScreensTests` compares the native route.

## Done when
- [x] `NOTES.md` lists files, what was verified and how (numbers), what was NOT verified, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning.
- [x] `status: done`, `owner:` empty, committed as `E3.6: <summary>`.
