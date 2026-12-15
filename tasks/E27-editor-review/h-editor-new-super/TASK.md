---
id: E27.h
title: Editor: "Новый" super, phase editor with live preview, ball art import, assign to characters, save
status: done
estimate: 90m
depends: E27.g
scope: godot/Scripts/TeamEditor/; godot/Scripts/Boot/RomPicker.cs; src/Game.Content/Teams/; src/Game.Core/Shots/; tests/Game.Core.Tests/Shots/; tests/Game.Content.Tests/Teams/; data/text/; docs/CONTENT_PACKS.md; tasks/E27-editor-review/h-editor-new-super/
owner:
assignee: claude
needs: rom
---

# E27.h Editor: new super

Before you start: read `tasks/E27-editor-review/c-supers-tab/NOTES.md`, `d-super-export/NOTES.md`, `docs/CONTENT_PACKS.md` §3.6.

## Goal
"+ Новый" on the supers tab starts a custom super from the selected one (its phases' values and its looks exported as art) or from an
exported PNG + JSON; the phases table becomes editable (class, scale, vertical speed, timer, next, touch-down, frames) with the preview
running the draft through Core; "Импорт графики" reads an edited sheet (problems listed); "Сохранить" writes the super into `my-teams`;
mod supers are listed after the classic ones and offered in the characters' super column; delete with confirmation.

## Steps
1. Draft model (Content) ↔ JSON; from a classic super (phases from `ShotPreview.Link`, frames from the path's looks).
2. UI: editable phases, art import, save/delete, list grouping; strings RU/EN.
3. Characters' super column lists custom supers; saving a team keeps the ref.
4. Smoke: new super from Brazil's, one phase changed, saved, assigned, previewed, deleted.

## Verify
Client build; TEAM EDITOR smoke; `python scripts/task.py test Game.Content.Tests "Super"`.
