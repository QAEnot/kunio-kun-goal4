---
id: E40.b
title: Place and resize team emblems, flags, banners and fan sections
status: done
estimate: 45m
depends: E40.a
scope: src/Game.Content/; tests/Game.Content.Tests/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E40-stadiums/b-objects/
owner:
assignee: codex
needs:
---

## Goal
Add reusable, movable stadium objects in the existing editor.

## Context
Developer approved follow-up to E40.a. Preserve user paint, legacy files and live score.

## Read first
E40.a notes, StadiumFile, StadiumCanvas, StadiumEditor, StadiumChoice.

## Steps
Persist object placement, build editor controls, composite into existing skin, test and export.

## Do not
Commit extracted graphics or change match simulation, packs or protocol.

## Verify
- python scripts/task.py test Game.Content.Tests "Stadium"
- scripts/Test-GodotClient.ps1

## Done when
- [x] The four kinds can be placed, moved, resized, saved and displayed in play.
