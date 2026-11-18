---
id: E1.6.c
title: Port the results screen far $2F = 02:BB5D (split by sub-screen if needed)
status: done
estimate: 60m
depends: E1.8
scope: src/Game.Core/Screens/Results/; src/Game.Core/Sound/ClassicNmi.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicHalfTimeMenu.cs; src/Game.Core/ClassicVictoryMotion.cs; tests/Game.Core.Tests/HeadlessMatchRunTests.cs; tests/Game.Core.Tests/Screens/Results/; tasks/E1-core-match/E1.6-results-screen/c-port/
owner:
needs: rom
---

# E1.6.c Results screen

See `../a-survey/NOTES.md`. Needs the driver flag $07E5 (E1.8).
