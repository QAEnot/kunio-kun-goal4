---
id: E40.e
title: Rotate stadium advertising text and images during matches
status: done
estimate: 40m
depends: E40.d
scope: src/Game.Presentation/; tests/Game.Presentation.Tests/; src/Game.Content/; tests/Game.Content.Tests/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E40-stadiums/e-boards/
owner:
assignee: codex
needs:
---

## Goal
Create animated advertising boards with alternating captions and imported pictures.

## Context
Developer approved the next stadium editor feature after E40.d. Keep art local.

## Read first
StadiumFile, StadiumObject, StadiumChoice, PpuFrameSource, StadiumEditor.Objects and gallery.

## Steps
Check presentation timing, persist rotating slides, preview and render in a live match, verify and export.

## Do not
Commit artwork or change simulation, network or existing stadium files.

## Verify
- python scripts/task.py test Game.Content.Tests "Stadium"
- scripts/Test-GodotClient.ps1

## Done when
- [x] Players can edit, preview, save and watch text and pictures alternate in the game.
