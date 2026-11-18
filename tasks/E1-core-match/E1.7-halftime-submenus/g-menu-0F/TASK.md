---
id: E1.7.g
title: Menu sub-screen $0F (05:B47C)
status: done
estimate: 60m
depends: E1.7.b
scope: src/Game.Core/Screens/HalfTime/ClassicMenuScreen0F.cs; tests/Game.Core.Tests/Screens/ClassicMenuScreen0FTests.cs; tasks/E1-core-match/E1.7-halftime-submenus/g-menu-0F/
owner:
needs: rom
---

# E1.7.g Menu sub-screen $0F (05:B47C)

Port `asm.py reach 05 B47C` like `ClassicMenuScreen7` (see ../a-survey/NOTES.md for the verification recipe). Routing: add the sub-screen to `ClassicHalfTimeMenu.Handles`/`Step` (one line each; coordinate with parallel leaves — the integrator resolves the two-line conflict). If it is larger than an hour, split by state table.
