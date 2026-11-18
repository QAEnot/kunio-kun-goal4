---
id: E1.7.h
title: Menu sub-screen $0D (05:A778)
status: done
estimate: 60m
depends: E1.7.b
scope: src/Game.Core/Screens/HalfTime/ClassicMenuScreen0D.cs; src/Game.Core/ClassicCpuSpace.cs; tests/Game.Core.Tests/Screens/ClassicMenuScreen0DTests.cs; tasks/E1-core-match/E1.7-halftime-submenus/h-menu-0D/
owner:
needs: rom
---

# E1.7.h Menu sub-screen $0D (05:A778)

Largest sub-screen (≈ 900 new instructions, 11 states). Split into child leaves by state if needed.
