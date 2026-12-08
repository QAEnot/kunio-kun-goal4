---
id: E19.e
title: Presentation: weather over the whole Fill area
status: done
estimate: 60m
depends: E19.d
scope: src/Game.Presentation/Modern/WideWeather.cs; src/Game.Presentation/ClassicPresentation.cs; tests/Game.Presentation.Tests/Modern/WideWeatherTests.cs; tasks/E19-fill-view/e-fill-weather/
owner:
assignee: claude
needs: rom
---

# E19.e Presentation: weather over the whole Fill area

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Under Fill the weather sprites cover R (640 × 256) with the original density, as E11.h did for 416 × 184.

## Context
E11.h adds one second particle set for the 16:9 margins. R is 2.5 screens wide and reaches 36 lines above `camY`.

## Read first
- `tasks/E11-modern-view/h-wide-weather/NOTES.md`.
- `src/Game.Presentation/Modern/WideWeather.cs`.

## Steps
1. Generalise the extra particle sets to cover any view rectangle (one set per 256 px column band, and lines above the camera top).
2. Test: rain 1-4 under Fill, density per pixel centre vs margins within 5 %, OAM drops matched as in `PrecipitationCoversTheViewWithTheOriginalDensity`.

## Do not
- Do not edit files outside `scope:`.
- Do not change RAM weather state (it stays presentation only).

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~Weather"
```
Expected: all pass.

## Done when
- [ ] Under Fill the weather sprites cover R (640 × 256) with the original density, as E11.h did for 416 × 184.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E19.e: …`.
