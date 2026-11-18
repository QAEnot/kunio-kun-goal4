---
id: E1.7.c
title: Menu sub-screen 8 (05:A0E0)
status: done
estimate: 60m
depends: E1.7.b
scope: src/Game.Core/Screens/HalfTime/ClassicMenuScreen8.cs; tests/Game.Core.Tests/Screens/MenuScreenRomCheck.cs; tests/Game.Core.Tests/Screens/ClassicMenuScreen8Tests.cs; tasks/E1-core-match/E1.7-halftime-submenus/c-menu-8/
owner:
needs: rom
---

# E1.7.c Menu sub-screen 8 (05:A0E0)

Port `asm.py reach 05 A0E0` like `ClassicMenuScreen7` (see ../a-survey/NOTES.md for the verification recipe). Routing: add the sub-screen to `ClassicHalfTimeMenu.Handles`/`Step` (one line each; coordinate with parallel leaves — the integrator resolves the two-line conflict). If it is larger than an hour, split by state table.
