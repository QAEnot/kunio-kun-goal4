---
id: E33.g
title: Draw a clean weather-independent minimap on the match HUD
status: done
estimate: 45m
depends: E33.f
scope: src/Game.Presentation/Modern/Hud.cs; src/Game.Presentation/Modern/HudMap.cs; src/Game.Presentation/Modern/FieldLayer.cs; src/Game.Presentation/Modern/ModernView.cs; src/Game.Presentation/ClassicPresentation.cs; tests/Game.Presentation.Tests/Modern/HudTests.cs; tests/Game.Presentation.Tests/Modern/FieldReadabilityTests.cs; tasks/E33-match-stats/g-minimap/
owner:
assignee: codex
needs:
---

# E33.g Minimap

## Goal
Draw clean markings and grass bands across the available map area. Omit puddles and weather effects.

## Context
Developer request on 2026-12-21. The current HUD samples live field tiles including wet patches and stadium decoration.

## Read first
E33.f NOTES, Hud, FieldLayer, ModernView, HudTests and FieldReadabilityTests.

## Steps
1. Measure the field geometry, grass bands and palettes on the local pack.
2. Draw a schematic pitch with one-pixel lines and project markers into the same bounds.
3. Check all surfaces, weather independence and panel sizes.

## Do not
Keep gameplay, the main pitch, the weather meters and commentary unchanged. No assets in git.

## Verify
Run `python scripts/task.py test Game.Presentation.Tests "HudTests|FieldReadabilityTests|CommentaryTests|ModernViewTests"` and `powershell -File scripts/Test-GodotClient.ps1`. All must pass.

## Done when
- [ ] Clean pitch and readable players in both HUD layouts, with tests and NOTES.md.
