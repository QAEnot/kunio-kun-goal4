---
id: E1.9.a
title: Core runs the full NMI's weather routines
status: done
estimate: 60m
depends: E4.3.n, E4.3.x
scope: src/Game.Core/Weather/; src/Game.Core/Sound/ClassicNmi.cs; src/Game.Presentation/Port/ClassicWeather*.cs; src/Game.Presentation/Port/ClassicNmiFrame.cs; src/Game.Presentation/ClassicPresentation.cs; tests/Game.Core.Tests/Weather/; tests/Game.Presentation.Tests/Port/Weather*Tests.cs; tests/Game.Presentation.Tests/ClassicPresentationTests.cs; tasks/E1-core-match/E1.9-nmi-weather/a-weather-in-core/
owner:
assignee: claude
needs: rom
---

# E1.9.a Core runs the full NMI's weather routines

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and
`tasks/E1-core-match/E1.9-nmi-weather/GROUP.md`.

## Goal
Every full NMI that Core reports (`$4F` bits 7 and 6 set) applies the weather routines' RAM effects in Core, so a
headless match has the console's `$0466` and weather state, and `ClassicPresentation.KnownCoreGap` is empty.

## Context
- The weather ports (E4.3.e/f/r/s) are verified against the ROM and touch RAM only. They live in
  `src/Game.Presentation/Port/` because they were ported as presentation; Core cannot reference that project.
- `ClassicNmi` (Core) calls the frame sink and then the sound driver for each NMI. FC3D runs the weather before
  the sound driver (07:FCAF-FCBE).
- `ClassicPresentationTests` measured the difference: `$0466` 82→02 and 84→04 within 3000 steps.

## Read first
- `src/Game.Presentation/Port/ClassicWeatherA.cs` … `D.cs` and their tests.
- `src/Game.Core/Sound/ClassicNmi.cs` (every NMI kind and its order).
- `python research/tools/asm.py list 07 FC3D --max 70`.

## Steps
1. Move the four weather classes to `src/Game.Core/Weather/` (namespace `Kunio.Game.Core`, internal or public as
   Presentation needs), keep their tests passing (move them to `tests/Game.Core.Tests/Weather/`).
2. In `ClassicNmi`, for each NMI where Core models the full frame (`$4F` & $C0 = $C0), run D993, D891, DB78, DA81,
   DCB1 before the sound driver. Decide and document which NMI kinds (Frame, FlushWait, FlushFrame, StepFrames)
   this applies to, with ROM evidence.
3. `ClassicNmiFrame` must not run them a second time on the same RAM (presentation runs Core's effects once).
4. Re-run every Core test; record which gameplay hashes or trace tests change and why.

## Do not
- Do not change the weather algorithms.
- Do not hide the difference in tests (no new exclusions).

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```
Expected: all pass; `ClassicPresentationTests` reports no Core gap.

## Done when
- [x] Headless and presentation runs agree on `$0466` and the weather bytes the simulation reads.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E1.9.a: …`.
