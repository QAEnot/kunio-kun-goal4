---
id: E41.f
title: Edit reusable stadium animations and manage layers
status: done
estimate: 60m
depends: E41.e
scope: src/Game.Content/; src/Game.Presentation/; tests/Game.Content.Tests/; tests/Game.Presentation.Tests/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E41-content-editor/f-animation-layers/
owner:
assignee: codex
needs:
---

## Goal
Author custom animated objects on either stadium map and manage named, grouped layers.
## Context
Developer requested the complete animation and layer editor follow-up to E41.e.
## Read first
StadiumFile, StadiumObject, StadiumSkin, StadiumChoice and StadiumEditor.
## Steps
1. Add validated embedded clips, playback and compositing.
2. Add names, visibility, lock and group controls with undo.
3. Add a timeline, drawing, PNG sequence and sheet tools, preview and reuse.
4. Verify through targeted tests, headless smoke and local Windows demo.
## Do not
Change gameplay, network protocol or music. Keep generated art outside Git.
## Verify
- python scripts/task.py test Game.Content.Tests "Stadium"
- python scripts/task.py test Game.Presentation.Tests "StadiumSkinTests"
- Godot smoke
## Done when
- [x] Editable animations and layer operations persist and reach the match.
