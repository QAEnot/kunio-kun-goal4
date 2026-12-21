---
id: E41.m
title: Direct synchronized stadium layers with motion keys and event sequences
status: todo
estimate: 55m
depends: E41.l
scope: src/Game.Content/Packs/Stadium*.cs; src/Game.Presentation/Modern/StadiumSkin*.cs; godot/Scripts/Boot/StadiumChoice.cs; godot/Scripts/TeamEditor/Stadium*.cs; godot/Scripts/TeamEditor/Stadium*.cs.uid; tests/Game.Content.Tests/Stadium*.cs; tests/Game.Presentation.Tests/Modern/Stadium*.cs; docs/CONTENT_PACKS.md; deploy/release/README.ru.txt; tasks/E41-content-editor/m-scene-timeline/
owner:
assignee: codex
needs:
---

## Goal
Give stadium layers a shared timeline, motion keys, synchronized starts and staggered reactions to match events.
## Context
Developer approved the complete second editor block after the object library.
## Read first
E41 GROUP.md, StadiumObject, StadiumSkin overlays, StadiumChoice and the layers and animation editors.
## Steps
1. Add optional, bounded per-layer sequences to designs and object templates.
2. Sample the same motion and visibility in previews and matches using presentation ticks.
3. Add a shared, scrubbable editor with layer selection, timing, position keys, synchronization and preview.
4. Verify persistence, legacy designs, playback and editor operations. Document the controls.
## Do not
Change gameplay, network behavior, ROMs or release tags. Never commit assets.
## Verify
Run Game.Content.Tests, Game.Presentation.Tests, Godot smoke and local exported client verification.
## Done when
- [ ] Layers can be synchronized, moved with keyframes and sequenced by event in the editor and match.
