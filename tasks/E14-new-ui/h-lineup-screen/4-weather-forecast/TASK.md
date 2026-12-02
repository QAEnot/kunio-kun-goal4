---
id: E14.h.4
title: Locker room "Погода" (T358 02/88, original 02/08 weather forecast)
status: todo
estimate: 60m
depends: E14.h.1
scope: godot/Scripts/Ui/Screens/; E14-new-ui/h-lineup-screen/4-weather-forecast/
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
