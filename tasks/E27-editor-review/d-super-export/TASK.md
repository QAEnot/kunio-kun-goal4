---
id: E27.d
title: Super export: ball frames sprite sheet (PNG) and JSON (trajectory, power, phases)
status: done
estimate: 45m
depends: E27.c
scope: src/Game.Content/Teams/; tests/Game.Content.Tests/Teams/; src/Game.Core/Shots/; tests/Game.Core.Tests/Shots/; godot/Scripts/TeamEditor/; godot/Scripts/Boot/RomPicker.cs; data/text/; docs/CONTENT_PACKS.md; tasks/E27-editor-review/d-super-export/
owner:
assignee: claude
needs: rom
---

# E27.d Super export

## Goal
An "Экспорт" button on the supers tab writes `<name>.png` (the super's ball frames in order of first use, effect colours, labelled)
and `<name>.json` (id, name, power of the selected character, phases: link id, subtype, speed scale, vertical speed, timer or
"distance", touch-down wait, script steps with durations and frames; the trajectory per frame: x, y, z, phase, ball frame). The JSON
is the shape E27.e's custom super file starts from, so an exported classic super can be imported as a new one later.

## Steps
1. `SuperSheet` (Game.Content): JSON model and PNG of the frames (IndexedPng / RGBA as the ball needs).
2. Button + save dialog; strings RU/EN.
3. Tests: export of every classic super (frames non-empty, phases equal to the ROM chain, trajectory frames = `ShotPreview` path).

## Verify
`python scripts/task.py test Game.Content.Tests "SuperSheet"`.
