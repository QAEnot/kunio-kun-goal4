---
id: E27.q
title: Team tab: the super column's list picks the wrong super with the mouse
status: ready
estimate: 30m
depends: E27.h
scope: godot/Scripts/TeamEditor/TeamEditorView.cs; godot/Scripts/TeamEditor/SupersView.cs; tasks/E27-editor-review/q-super-list-mouse/
owner:
assignee: claude
needs:
---

# E27.q Super list and the mouse

## Goal
The developer (2026-12-16): in the team editor, the Team tab, a character's super cannot be chosen with the mouse.

## Plan
- Godot's Tree reads a range cell's options as `text:id` (`get_slicec(':', 0)` the text, `get_slicec(':', 1).to_int()` the id)
  and the popup sets the cell to that id. Super names with a colon ("Звено $09: …", "T358: …") get id 0 (or a digit of
  their tail), so the mouse picks "Ordinary shot" or another super; the arrow keys change the index and work.
- Every option of a Tree list cell goes through one helper: no `,` (already " /") and no `:` (": " → " — ").

## Verify
Client build and smoke; the super column's options contain no ':'; a mouse pick in the editor.
