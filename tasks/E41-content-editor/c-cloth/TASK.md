---
id: E41.c
title: Animate flags and fabric banners and import fan PNG sheets
status: done
estimate: 45m
depends: E41.b
scope: src/Game.Content/; src/Game.Presentation/; tests/Game.Content.Tests/; tests/Game.Presentation.Tests/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E41-content-editor/c-cloth/
owner:
assignee: codex
needs:
---

## Goal
Animate team flags and fabric banners, import PNG sheets for fan reactions.
## Context
Developer approved the follow-up to E41.b.
## Read first
StadiumObject, StadiumChoice, StadiumSkin and editor.
## Steps
Implement presentation and authoring controls, verify transitions and PNG roundtrip.
## Do not
Modify gameplay, network or original files. Keep assets outside Git.
## Verify
- python scripts/task.py test Game.Content.Tests "Stadium"
- python scripts/task.py test Game.Presentation.Tests "StadiumSkinTests"
- Godot smoke
## Done when
- [x] Both cloth types animate in preview and matches, PNG sheets work with undo and persistence.
