---
id: E41.n
title: Select, copy and transform stadium pixels across frames
status: done
estimate: 55m
depends: E41.m
scope: src/Game.Content/Packs/Stadium*.cs; godot/Scripts/TeamEditor/Stadium*.cs; godot/Scripts/TeamEditor/Stadium*.cs.uid; tests/Game.Content.Tests/Stadium*.cs; docs/CONTENT_PACKS.md; deploy/release/README.ru.txt; tasks/E41-content-editor/n-pixel-tools/
owner:
assignee: codex
needs:
---

## Goal
Edit rectangular pixel regions in stadium art and apply operations across animation frames.
## Context
Developer requested drawing tools after E41.m. Preserve palette indices, transparency and per-frame timing.
## Read first
E41 GROUP.md, StadiumAnimationCanvas, StadiumEditor.Animation, Timeline, Crowd, Tiles and StadiumAnimation.
## Steps
1. Add tested pixel selection, clipboard, reflection and rotation operations.
2. Connect input, multi-frame editing and undo in the stadium editor.
3. Exercise the tools in Godot and document the workflow.
## Do not
Modify gameplay, ROMs, released builds or commit assets.
## Verify
Run dotnet test tests/Game.Content.Tests, Godot smoke and Windows export smoke.
## Done when
- [x] Selection, copy and paste, reflection, rotation and multi-frame edits work and undo together.
