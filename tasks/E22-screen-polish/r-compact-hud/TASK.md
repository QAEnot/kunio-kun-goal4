---
id: E22.r
title: Adapt the modern HUD to 4:3, fit the window and animate scene gaps
status: done
estimate: 60m
depends: E22.q, E30.v
scope: godot/Scripts/; src/Game.Presentation/Modern/; tests/Game.Presentation.Tests/Modern/; tasks/E22-screen-polish/r-compact-hud/
owner:
assignee: codex
needs:
---

# E22.r Compact HUD and scene transitions

## Goal
Show the modern localized match HUD in 4:3. Size the window to the selected format and show the waiting ball during scene gaps.

## Context
Developer request on 2026-12-20. Keep the match visibility rule and gameplay timing.

## Read first
- E22 GROUP.md, ModernView.cs, Hud.cs, VideoApplier.cs and WaitingLayout.cs.

## Steps
1. Fit the clock, scores, map and weather to the narrow view.
2. Derive the windowed size from the format and the configured dimensions.
3. Reuse the waiting ball on blank transitions and test the changed paths.

## Do not
- Change simulation, content or protocol.

## Verify
- Run `python scripts/task.py test Game.Presentation.Tests "HudTests|ModernViewTests|Waiting|FillCanvas|FillView"` and the Godot smoke. Expect all checks to pass.

## Done when
- [ ] Modern 4:3 HUD, window fitting and animated transitions verified.
- [ ] NOTES.md records results and follow-up.
