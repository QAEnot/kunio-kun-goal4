---
id: E14.k
title: Developer review fixes 3: number-only marks, minimap markings on every surface, penalty junction
status: done
estimate: 45m
depends: E14.j
scope: src/Game.Presentation/Modern/Hud.cs; src/Game.Presentation/Modern/FieldLayer.cs; tests/Game.Presentation.Tests/Modern/; godot/Scripts/Boot/RomPicker.cs; E14-new-ui/k-review-fixes-3/
owner:
assignee: claude
needs: 
---

# E14.k Developer review fixes 3: number-only marks, minimap markings on every surface, penalty junction

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The developer's review of 2026-12-02:
1. A human's mark on the minimap is just the number, no square.
2. With the surface "grass" the match starts on earth with puddles.
3. A small square on the penalty area's line in the 16:9 view (the original has it too): remove it and draw the line right.
4. The minimap's markings are not visible and its colours are still bright: a little dimmer.

## Steps
1. Marks; 2. reproduce; 3. the junction tile; 4. line detection that works on earth and sand; tests.
