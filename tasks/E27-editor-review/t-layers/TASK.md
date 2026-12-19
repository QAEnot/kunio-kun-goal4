---
id: E27.t
title: Editable player bodies and persistent pixel layers
status: done
estimate: 55m
depends: E27.s
scope: src/Game.Core/Sprites/; src/Game.Core/Flow/CustomSkill.cs; src/Game.Content/Teams/; src/Game.Presentation/Modern/T358Players.cs; godot/Scripts/TeamEditor/; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Ui/MenuSprites.cs; godot/Scripts/Ui/Screens/TeamSelectScreen.cs; godot/Scripts/Ui/Screens/TeamSelectView.cs; godot/Scripts/Net/NetTeamSelectView.cs; docs/CONTENT_PACKS.md; data/text/; tests/Game.Content.Tests/Teams/; tests/Game.Presentation.Tests/Modern/T358PlayersTests.cs; docs/ART_EDITOR.ru.md; docs/CUSTOM_SKILLS.ru.md; tasks/E27-editor-review/t-layers/
owner:
assignee: codex
needs:
---

# E27.t Layers and bodies

## Goal
Draw body variations and separate layers, keep them editable after a reload and show the result in matches.

## Context
The developer approved the next editor stage after E27.s. Preserve the existing shared head tile model, kits and unmodified art files.

## Read first
- E27 GROUP.md, E27.s notes, TeamArt, TeamArtSheet, T358Players, ArtEditorView, SkillsView.

## Steps
1. Add validated optional drawing data, pose composition, selection and kit previews, and match rendering.
2. Add layer controls, body and keeper editing, snapshots, preview, skill layers and documentation.
3. Exercise drawing, serialization, isolation, rendering, editor reload and export.

## Do not
- Do not change simulation rules, write to the pack, publish a release or commit extracted data.

## Verify
- Game.Content.Tests TeamArt, Skill, TeamRegistryTests and TextTests. Game.Presentation.Tests T358PlayersTests. Godot editor and Windows build smoke.

## Done when
- [x] Existing and layered artwork round-trip, isolated body edits and layers appear on screen, checks pass.
