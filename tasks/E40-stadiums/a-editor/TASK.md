---
id: E40.a
title: Create and use stadium, field and stand designs
status: done
estimate: 60m
depends: E39.a
scope: src/Game.Presentation/; src/Game.Content/; tests/Game.Presentation.Tests/; tests/Game.Content.Tests/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E40-stadiums/
owner:
assignee: codex
needs:
---

## Goal
Create, preview, store and apply reusable local pitch and stand designs.

## Context
E39.a provides common editor tabs. The field layer and the goal and break stadium use separate backgrounds.

## Read first
FieldLayer, ClassicPresentation, StadiumArt, ModernView, TeamEditorView and PpuFrameSource.

## Steps
1. Inspect rendered field and stadium layouts from a local pack.
2. Implement presentation-only layers, storage, editor, selection and fallback.
3. Exercise changes in the game and exported client.

## Do not
Change simulation, gameplay hash, ROM, protocol or pack data. Never commit generated artwork.

## Verify
- python scripts/task.py test Game.Presentation.Tests "Stadium|FieldLayerTests|GoalFieldTiles"
- python scripts/task.py test Game.Content.Tests "Stadium"
- scripts/Test-GodotClient.ps1

## Done when
- [x] Editor saves and reloads a design, both backgrounds render correctly, tests and smoke pass.
