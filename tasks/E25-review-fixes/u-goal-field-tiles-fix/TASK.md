---
id: E25.u
title: Fix the field tiles garbled after a goal (needs the developer's screenshot and conditions)
status: blocked
estimate: 90m
depends: E25.t
scope: godot/Scripts/Video/; godot/Scripts/Net/NetMatchRunner.cs; src/Game.Presentation/; tests/Game.Presentation.Tests/; tasks/E25-review-fixes/u-goal-field-tiles-fix/
owner:
assignee: claude
needs: developer: a screenshot of the garbled field, offline or network, view (16:9 / fill / classic), weather, T358 stadium art on/off
---

# E25.u Fix the field tiles garbled after a goal

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The field shows no wrong tiles after a goal (developer's review 2026-12-15), with the cause shown by a reproduction.

## Context
E25.t rejected the network-picture hypothesis for a plain case (`t-goal-field-tiles/NOTES.md`): redraws on wrong inputs and skipped
steps around a goal leave VRAM and the field layer as the true run's. Open candidates: T358 stadium art, rain footprints/puddles,
the fill view, deeper rollbacks, goals at the field's ends.

## Read first
- `tasks/E25-review-fixes/t-goal-field-tiles/NOTES.md`; `tests/Game.Presentation.Tests/GoalFieldTilesTests.cs`.
- `src/Game.Presentation/Modern/FieldLayer.cs` (Load, Write, EnterView); `ClassicPresentation.Render` / `RenderField`.

## Steps
1. With the developer's conditions, reproduce in the probe (or the client with screenshots after each goal).
2. Find the write or state that leaves the wrong tiles; fix it in the presentation; a test that fails before.

## Do not
- Do not change Game.Core or the match state: drawing only.

## Verify
`KUNIO_SLOW_PROBES=1` and `python scripts/task.py test Game.Presentation.Tests "GoalFieldTiles"`.

## Done when
- [ ] Cause with evidence; fixed; test; `NOTES.md`.
