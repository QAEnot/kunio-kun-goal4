---
id: E14.j
title: Developer review fixes 2: sprites stay in the pause, minimap number without a box
status: done
estimate: 30m
depends: E14.i
scope: src/Game.Presentation/Modern/SpriteLayer.cs; src/Game.Presentation/Modern/Hud.cs; tests/Game.Presentation.Tests/Modern/; E14-new-ui/j-review-fixes-2/
owner:
assignee: claude
needs: 
---

# E14.j Developer review fixes 2: sprites stay in the pause, minimap number without a box

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The developer's review of 2026-12-02:
- in the pause the players' sprites disappear: they must stay;
- the own player's mark on the minimap has a red background: it must be transparent, with a small black outline if needed.

## Steps
1. `SpriteLayer.Build` keeps the last parts while paused, as the original keeps its OAM; test.
2. The human's number on the map: white digits in a black outline, no box; tests.
