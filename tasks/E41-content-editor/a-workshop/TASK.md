---
id: E41.a
title: Edit stand tiles, load local music and test matches from KunioEditor
status: done
estimate: 55m
depends: E40.e
scope: src/Game.Content/; src/Game.Presentation/; tests/Game.Content.Tests/; tests/Game.Presentation.Tests/; godot/Scripts/; scripts/Export-Client.ps1; docs/CONTENT_PACKS.md; tasks/E41-content-editor/
owner:
assignee: codex
needs:
---

## Goal
Export editable PNG stand templates, edit tiles directly, reuse local music and launch a playable test match from a content editor home page.

## Context
Developer supplied a local music folder and approved continuing editor integration.

## Read first
StadiumArt, StadiumPreview, StadiumEditor, MusicEditor, TeamEditorView, RomPicker and MatchRunner.

## Steps
Verify sources, implement tile and music workflows, integrate navigation and test match, verify and export.

## Do not
Commit local assets or change simulation, network or original files.

## Verify
- python scripts/task.py test Game.Content.Tests "Stadium|Music"
- scripts/Test-GodotClient.ps1

## Done when
- [x] The standalone editor loads the collection, exports and edits tiles and launches a test match.
