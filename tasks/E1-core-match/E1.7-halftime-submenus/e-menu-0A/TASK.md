---
id: E1.7.e
title: Menu sub-screen $0A (05:A281)
status: done
estimate: 60m
depends: E1.7.b
scope: src/Game.Core/Screens/HalfTime/ClassicMenuScreen0A.cs; src/Game.Core/Screens/ClassicTextWriter.cs; tests/Game.Core.Tests/Screens/ClassicMenuScreen0ATests.cs; tasks/E1-core-match/E1.7-halftime-submenus/e-menu-0A/
owner:
needs: rom
---

# E1.7.e Menu sub-screen $0A (05:A281)

Port `asm.py reach 05 A281` like `ClassicMenuScreen7` (see ../a-survey/NOTES.md for the verification recipe). Routing: add the sub-screen to `ClassicHalfTimeMenu.Handles`/`Step` (one line each; coordinate with parallel leaves — the integrator resolves the two-line conflict). If it is larger than an hour, split by state table.
