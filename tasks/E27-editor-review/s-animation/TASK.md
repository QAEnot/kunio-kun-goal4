---
id: E27.s
title: Pixel tools, selection and skill animation timeline
status: done
estimate: 55m
depends: E27.r
scope: godot/Scripts/TeamEditor/; godot/Scripts/Boot/RomPicker.cs; data/text/; docs/ART_EDITOR.ru.md; docs/CUSTOM_SKILLS.ru.md; tasks/E27-editor-review/s-animation/
owner:
assignee: codex
needs:
---

# E27.s Pixel tools and skill animation

## Goal
Extend the shared art canvas and provide a visual phase timeline for custom skills.

## Context
The developer approved the first two follow-ups to E27.r. One phase already represents one pose with a duration and gameplay commands.

## Read first
- E27 and E35 GROUP.md, E27.r notes, ArtCanvas, ArtEditorView and SkillsView.

## Steps
1. Add selection, pixel transforms, shapes, brush sizes, colour replacement, wheel zoom and pan.
2. Add onion skins, thumbnail reordering, duplication, duration, variable looping playback and frame transfer.
3. Exercise edits, cancellation, save and reload in Godot and document the controls.

## Do not
- Do not change simulation, team data formats or publish a release.

## Verify
- Game.Content.Tests TeamArt, SuperFileTests, TextTests and TeamRegistryTests.
- Game.Presentation.Tests T358PlayersTests. Godot editor and exported client smoke tests.

## Done when
- [x] Both toolsets work with protected artwork and custom skill frames. Tests and notes are complete.
