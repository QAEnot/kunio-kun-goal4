---
id: E11.h
title: Wide weather: rain, snow and lightning over the whole 16:9 view
status: done
estimate: 60m
depends: E11.g
scope: src/Game.Presentation/Modern/WideWeather.cs; src/Game.Presentation/ClassicPresentation.cs; tests/Game.Presentation.Tests/Modern/WideWeatherTests.cs; E11-modern-view/h-wide-weather/
owner:
assignee: claude
needs: rom
---

# E11.h Wide weather: rain, snow and lightning over the whole 16:9 view

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Under the `Wide` rule (E11.g) the weather covers the whole 416 px view by the game's own rules, not by a separate
cosmetic effect (developer, 2026-11-26: "the same for the rain").

## Context
The weather effects (07:D993 and the others in `src/Game.Core/Weather/`) keep 12 sprites in OAM $00..$2F, in 256 px
screen coordinates, with their state in RAM ($0100/$010C, counter `$03AE`, offset `$013D` from `ClassicStorm`). With
a 416 px view the original 12 drops cover only the centre.

## Read first
- `src/Game.Core/Weather/ClassicWeatherA.cs`..`D.cs`, `src/Game.Core/ClassicStorm.cs`; `research/notes/MODERN_VIEW.md` §3.

## Steps
1. From the ROM code, write down each effect's rule: start table, motion, wrap, use of `$013D`, and whether its state
   is read by anything other than the OAM writer. List every reader in `NOTES.md`.
2. Under `Wide`, extend each effect to the extra width with the same rules: extra drops in an extension state outside
   the 2 KiB RAM (saved and hashed with the match, as in E11.g). The start positions for the extra drops follow the
   original table's spacing; state the chosen formula and why. The 12 original drops and their RAM stay as they are.
3. Lightning and wind sprites placed in screen coordinates: use the wide view's left edge.
4. Tests: under `Classic` the weather RAM and OAM equal the ROM's (existing tests); under `Wide`, drop density per
   256 px equals the original's across the whole view, and the run is deterministic.

## Do not
- Do not change the weather under `Classic`.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [x] Weather over the whole wide view with tests; `Classic` unchanged.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E11.h: …`.
