---
id: E33.f
title: Use the full classic HUD band under the field
status: done
estimate: 30m
depends: E33.e
assignee: codex
owner:
needs:
scope: src/Game.Presentation/Modern/; tests/Game.Presentation.Tests/Modern/; godot/Scripts/Video/SceneTransition.cs; tasks/E33-match-stats/f-compact-height/
---

# E33.f Compact height

## Goal
Remove the black gap below the 4:3 field by fitting the HUD to its whole band.

## Context
The 240-line view centres the wide 50-line panel below a 184-line pitch.

## Read first
- ModernView.Compose, Hud.Render, Hud.Commentator, SceneTransition, HudTests.

## Steps
1. Use the full remaining height and space the compact panels.
2. Keep the existing field and minimap coordinates.
3. Check both formats and the goal and restart pictures.

## Do not
Change game rules, field visibility or wide HUD layout. Keep images local.

## Verify
Run python scripts/task.py test Game.Presentation.Tests "HudTests|CommentaryTests|ModernViewTests" and Godot smoke.

## Done when
- [x] Frames reviewed, tests passing and NOTES.md written.
