---
id: E27.o
title: Template shared block: show each head group with a body
status: done
estimate: 45m
depends: E27.k
scope: src/Game.Content/Teams/TeamArtSheet.cs; tests/Game.Content.Tests/Teams/TeamArtSheetTests.cs; research/notes/SPRITE_TEMPLATE.md; tasks/E27-editor-review/o-template-frame-body/
owner:
assignee: claude
needs:
---

# E27.o Template frame with a body

## Goal
The developer (2026-12-16, screenshot of the template PNG): the shared-block cell "26" shows a head alone; expected the sprite
with its body. The shared block draws each head group's first frame; group {$26, $27} starts with the body-less $26 (E27.k).
Draw a frame of the group that has a body ($27), keeping the template's geometry and import.

## Verify
TeamArtSheet tests; the exported template's cell shows $27 with its body; old templates still import.
