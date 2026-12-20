---
id: E33.c
title: Live HUD commentary, wind and ROM stoppage time
status: done
estimate: 60m
depends: E33.a, E22.r
assignee: codex
owner:
needs:
scope: src/Game.Core/Sprites/T358SpriteImage.cs; src/Game.Presentation/Modern/; tests/Game.Presentation.Tests/Modern/; tests/Game.Core.Tests/ClassicMatchClockTests.cs; godot/Scripts/Video/PpuFrameSource.cs; godot/Scripts/Settings/ClientText.cs; data/text/; tasks/E33-match-stats/c-commentator/
---

# E33.c Live HUD commentary

## Goal
Place weather and scores left of the map and an animated commentator on its right. Verify LOSS.

## Context
Developer request 2026-12-20. Use the supplied female sprite poses and E33 decisions.

## Read first
- Hud.cs, MatchFact.cs, PpuFrameSource.cs, ClassicMatchClock.cs and 07:D6E7.

## Steps
1. Compare stoppage states to the local ROM.
2. Compose a portrait from the local pack, drive expressions and translated calls from match decisions.
3. Fit both layouts, wind direction and LOSS and cover them with tests.

## Do not
Change gameplay, record by default or commit graphics.

## Verify
Run python scripts/task.py test Game.Core.Tests ClassicMatchClockTests and python scripts/task.py test Game.Presentation.Tests "HudTests|ModernViewTests|FillCanvas|FillView". Expect all green. Run client smoke.

## Done when
- [ ] Both layouts checked, findings and test results recorded in NOTES.md.
