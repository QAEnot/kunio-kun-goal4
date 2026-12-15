---
id: E27.h
title: Editor: new super (Новый), phase editor, ball graphics import, assign to characters, save
status: todo
estimate: 90m
depends: E27.g
scope: godot/Scripts/TeamEditor/; src/Game.Content/Teams/; data/text/; godot/Scripts/Boot/RomPicker.cs; tasks/E27-editor-review/h-editor-new-super/
owner:
assignee: claude
needs: rom
---

# E27.h Editor: new super

## Goal
"Новый" on the supers tab starts a super from the selected one (or from an exported JSON + PNG); phases are edited in a table with
the live preview; the ball sheet is imported (problems listed); the super is saved into the mod and offered in the characters'
super column. Smoke: a custom super saved, assigned, previewed.
