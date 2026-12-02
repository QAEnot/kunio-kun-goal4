---
id: E14.l
title: Developer review fixes 4: bot dots outlined, B goes back a setting, penalty junction by CHR bank
status: done
estimate: 45m
depends: E14.k
scope: src/Game.Presentation/Modern/Hud.cs; src/Game.Presentation/Modern/FieldLayer.cs; tests/Game.Presentation.Tests/Modern/; godot/Scripts/Ui/; godot/Scripts/Boot/RomPicker.cs; E14-new-ui/l-review-fixes-4/
owner:
assignee: claude
needs: 
---

# E14.l Developer review fixes 4: bot dots outlined, B goes back a setting, penalty junction by CHR bank

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The developer's review of 2026-12-02:
1. The bots' dots on the minimap in an outline, so they never merge with any surface.
2. B in the settings returns to the previous setting.
3. (planned separately: E14.m, E14.h, E14.n) the original's versus animation and the half settings screen.
4. The square on the penalty line now shows inside the 4:3 window and vanishes outside it.
