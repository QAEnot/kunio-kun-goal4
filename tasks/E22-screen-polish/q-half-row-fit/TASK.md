---
id: E22.q
title: Half time row fits the 256-px screen (five values)
status: done
estimate: 20m
depends: E22.k
scope: godot/Scripts/Ui/Screens/MatchSettingsScreen.cs; godot/Scripts/Boot/RomPicker.cs; tasks/E22-screen-polish/q-half-row-fit/
owner:
assignee: claude
needs: 
---

# E22.q Half time row fits the 256-px screen (five values)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
The match settings' half time row (1, 2, 3, 4 min and the own value) is drawn whole on the 256-px screen, the
cursor included (developer, 2026-12-11: "1 мин не умещается на экране").

## Context
E22.k added 1 min: five 40-48 px values with T358's 16-px gap (E18.i) take 264-272 px, wider than the canvas,
so `TileCentre` gives a negative x and "1 мин" and its cursor are cut off.

## Steps
1. The row's gap is T358's 16 px when the row fits with the cursor's tile, otherwise one tile (8 px).
2. The client smoke checks the row's left edge (cursor included) and right edge stay on the screen.

## Do not
- Do not edit files outside `scope:`.
- Do not change the values or the default.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes.

## Done when
- [ ] The row and its cursor fit with every own value 1-10.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.q: …`.
