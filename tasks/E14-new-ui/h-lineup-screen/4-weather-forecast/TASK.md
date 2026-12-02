---
id: E14.h.4
title: Locker room "Погода" (T358 02/88, original 02/08 weather forecast)
status: done
estimate: 60m
depends: E14.h.1, E14.n
scope: godot/Scripts/Ui/Screens/; godot/Scenes/Ui/Forecast.tscn; src/Game.Core/ClassicSecondHalfSetup.cs; tests/Game.Core.Tests/Flow/HeldBreakTests.cs; data/text/; godot/Scripts/Boot/RomPicker.cs; E14-new-ui/h-lineup-screen/4-weather-forecast/
owner:
assignee: claude
needs: rom
---

# E14.h.4 Locker room "Погода" (T358 02/88, original 02/08 weather forecast)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer, 2026-12-02: "Погода" shows the weather that is set, counting that rain in the first half leaves puddles in the second,
more puddles in the third, a sea in the fourth. It shows, it does not change anything. T358's 02/88 is graphics only in our run; the
original's 02/08 (weather forecast) is ported as `ClassicMenuScreen8`; the puddle growth is the engine's half-time wetness (05:BB84,
research/notes/MATCH_OPTIONS.md `$05FB`).

## Context
- 02/08 = `ClassicMenuScreen8`; the wetness growth = 05:BB84 (`ClassicSecondHalfSetup`), table 05:BD0C.

## Read first
- `src/Game.Core/ClassicSecondHalfSetup.cs`, `godot/Scripts/Ui/Screens/WeatherScreen.cs`.

## Steps
1. The wetness of the half to come from Core, not a copy of the formula.
2. The screen: the set weather, the puddles, a picture; any button back.

## Do not
- Change the weather from this screen.

## Verify
- `HeldBreakTests.TheForecastIsTheWetnessOfTheNextHalf`; smoke `KUNIO SMOKE FORECAST ok`.

## Done when
- "Погода" in the locker room shows the weather and the coming half's puddles.

## Result (2026-12-02)
See NOTES.md.
