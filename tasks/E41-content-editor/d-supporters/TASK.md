---
id: E41.d
title: Stadium object library, animated drums, smoke and goal confetti
status: done
estimate: 45m
depends: E41.c
scope: src/Game.Content/; src/Game.Presentation/; tests/Game.Content.Tests/; tests/Game.Presentation.Tests/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E41-content-editor/d-supporters/
owner:
assignee: codex
needs:
---

## Goal
Place reusable stand objects and preview animated drums, smoke and goal confetti.
## Context
Developer approved the follow-up to E41.c.
## Read first
StadiumObject, StadiumChoice, StadiumSkin and editor.
## Steps
Add presets and local reuse, layered animation, controls, preview, tests and demo.
## Do not
Modify gameplay, network or original files. Keep assets outside Git.
## Verify
- python scripts/task.py test Game.Content.Tests "Stadium"
- python scripts/task.py test Game.Presentation.Tests "StadiumSkinTests"
- Godot smoke
## Done when
- [x] All three decorations work in the object library, preview and live renderer.
