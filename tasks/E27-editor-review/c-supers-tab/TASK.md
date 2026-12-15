---
id: E27.c
title: Team editor: "Супер-удары" tab with the supers list and an animated preview (kicker and ball with its frames)
status: done
estimate: 90m
depends: E27.b
scope: godot/Scripts/TeamEditor/; src/Game.Core/Shots/ShotPreview.cs; src/Game.Presentation/; tests/Game.Core.Tests/Shots/; tests/Game.Presentation.Tests/; godot/Scripts/Boot/RomPicker.cs; data/text/; tasks/E27-editor-review/c-supers-tab/
owner:
assignee: claude
needs: rom
---

# E27.c Supers tab and animated preview

Before you start: read `research/notes/SHOT_DATA.md` §1, §4, `research/notes/T358-SPRITES.md` (ball frames), `tasks/E7-content-mods/q-super-preview/NOTES.md`.

## Goal
Item 3 (view part): a tab "Супер-удары": the supers (id, name, owners in the registry, a "Новый" button over the list, disabled until
E27.h), and a preview that plays the selected super: a character of the shown team kicks, the ball flies along the Core path with its
own frames (the super's script), top and side views, play / pause / step / restart, phase list (link id, subtype, frames). The Team
tab loses the trajectory (its super column stays).

## Steps
1. `ShotPreview` records the ball's frame per step (the script's frame as the match draws it) and the kicker's movement.
2. The ball drawn by the code the match uses for the ball (check which renderer draws a super's ball frames in the modern view and
   reuse it); the kicker by `TeamArtSheet.Layout` with the kick state's frames.
3. Tab, list, preview control, phase table; strings RU/EN; smoke TEAM EDITOR checks one super's frames.
4. Tests: ball frames recorded for every super of both rules (non-empty, known frames).

## Verify
`python scripts/task.py test Game.Core.Tests "ShotPreview"`; editor frame; TEAM EDITOR smoke.
