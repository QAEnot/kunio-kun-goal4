---
id: E41.k
title: Share stadium objects and animated groups through a live catalogue
status: done
estimate: 55m
depends: E41.j
scope: src/Game.Content/Packs/StadiumArchive.cs; src/Game.Content/Packs/StadiumObjectLibrary.cs; src/Game.Content/Packs/StadiumFile.cs; godot/Scripts/TeamEditor/StadiumEditor*.cs; godot/Scripts/TeamEditor/StadiumEditor*.cs.uid; tests/Game.Content.Tests/StadiumObjectTests.cs; docs/CONTENT_PACKS.md; deploy/release/README.ru.txt; tasks/E41-content-editor/k-object-catalogue/
owner:
assignee: codex
needs:
---

## Goal
Save and share reusable objects and animations with live thumbnails and categories.
## Context
Developer requested the complete object library block. Extend existing presets, including multi-layer supporter sections.
## Read first
E41 GROUP.md, StadiumObjectLibrary, StadiumEditor.Presets, StadiumEditor.Layers and StadiumChoice.
## Steps
1. Keep old templates. Store independent groups and support bounded portable import/export including embedded badge data.
2. Add browsing by category, live thumbnails, preview and single-step placement across designs.
3. Exercise storage, bad files, playback, transfer and undo. Document the workflow.
## Do not
Commit assets, change simulation or alter the published release.
## Verify
Run Game.Content.Tests stadium tests and Godot headless workshop smoke.
## Done when
- [x] Objects and groups can be saved, found, previewed, shared and reused independently.
