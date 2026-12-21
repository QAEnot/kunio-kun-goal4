---
id: E41.b
title: Animate stadium crowds and preview match reactions
status: done
estimate: 55m
depends: E41.a
scope: src/Game.Content/; src/Game.Presentation/; tests/Game.Content.Tests/; tests/Game.Presentation.Tests/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E41-content-editor/b-crowd/
owner:
assignee: codex
needs:
---

## Goal
Animate the stands during visible match scenes with editable reactions and preview.
## Context
Developer approved the animated crowd follow-up to E41.a.
## Read first
StadiumSkin, StadiumChoice, ClassicPresentation, StadiumEditor and match flow.
## Steps
Confirm scene evidence, add saved animation settings, frame editing, live preview and match playback.
## Do not
Change gameplay, original assets, netcode or record local assets in Git.
## Verify
- python scripts/task.py test Game.Content.Tests "Stadium"
- python scripts/task.py test Game.Presentation.Tests "StadiumSkinTests"
- Godot smoke
## Done when
- [x] Editable crowd motion plays in preview and matches, old stadiums remain compatible.
