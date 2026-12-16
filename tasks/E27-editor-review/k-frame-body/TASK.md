---
id: E27.k
title: Art editor frame 26 shows the head only: draw its body
status: ready
estimate: 30m
depends: E27.j
scope: src/Game.Content/Teams/; src/Game.Core/Sprites/; godot/Scripts/TeamEditor/; tests/Game.Content.Tests/; tests/Game.Core.Tests/; tasks/E27-editor-review/k-frame-body/
owner:
assignee: claude
needs: rom
---

# E27.k Frame 26: body with the head

## Goal
The developer (2026-12-16): one frame ("Кадр 26" in the art editor) shows the head alone; it must show the body with the head, as
the match draws it. Find why its body pieces are missing (pieces, tiles, bank) and fix the layout; test on the pack.

## Verify
`python scripts/task.py test Game.Content.Tests "TeamArtSheet"`; capture of the art tab at that frame.
