---
id: E1.7.f
title: Menu sub-screen $0B (05:A576)
status: done
estimate: 60m
depends: E1.7.b
scope: src/Game.Core/Screens/HalfTime/ClassicMenuScreen0B.cs; tests/Game.Core.Tests/Screens/ClassicMenuScreen0BTests.cs; tasks/E1-core-match/E1.7-halftime-submenus/f-menu-0B/
owner:
needs: rom
---

# E1.7.f Menu sub-screen $0B (05:A576)

Port `asm.py reach 05 A576` like `ClassicMenuScreen7` (see ../a-survey/NOTES.md for the verification recipe). Routing: add the sub-screen to `ClassicHalfTimeMenu.Handles`/`Step` (one line each; coordinate with parallel leaves — the integrator resolves the two-line conflict). If it is larger than an hour, split by state table.
