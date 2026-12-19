---
id: E27.r
title: Direct colour selection, reversible palette previews and in-editor skill frame painting
status: done
estimate: 55m
depends: E27.q, E35.c
scope: godot/Scripts/TeamEditor/; godot/Scripts/Boot/RomPicker.cs; data/text/; docs/CUSTOM_SKILLS.ru.md; docs/SKILLS.ru.md; docs/ART_EDITOR.ru.md; scripts/Build-Release.ps1; deploy/release/README.ru.txt; docs/BUILD.md; tasks/E27-editor-review/r-palette/
owner:
assignee: codex
needs:
---

# E27.r Palette and drawing

## Goal
Bring the approved palette prototype into the team editor for heads, emblems and custom skill frames.

## Context
The developer asked for intuitive in-editor painting. Preserve existing file formats and shared colour semantics.

## Read first
- E27 GROUP.md, E35 GROUP.md, research/notes/SPRITE_TEMPLATE.md.
- ArtEditorView, AnimationView, SkillsView and TeamArtSheet.

## Steps
1. Direct selection and sampling, keyboard shortcuts, grouped swatches, highlight and undo.
2. Live preview, HEX and shades, secondary colour, recent colours and safe copying.
3. Reuse the drawing tools for individual skill frames and verify persistence.

## Do not
- Do not change gameplay, publish releases or edit tracked content outside the stated scope.

## Verify
- Game.Content.Tests TeamArt, SuperFileTests, TextTests and TeamRegistryTests.
- Game.Presentation.Tests T358PlayersTests. Godot editor and exported client smoke tests.

## Done when
- [x] The player and emblem palettes are distinct and reversible, custom skill frames can be painted and the editor smoke covers editing and reloading.
