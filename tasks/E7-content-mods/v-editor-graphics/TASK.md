---
id: E7.v
title: Team editor: graphics tab (pixel tools on frames and tiles, colours, template export/import)
status: done
estimate: 60m
depends: E7.u
scope: godot/Scripts/TeamEditor/; src/Game.Content/; tasks/E7-content-mods/v-editor-graphics/
owner:
assignee: claude
needs: rom
---

# E7.v Team editor: graphics tab

Before you start: read `research/notes/SPRITE_TEMPLATE.md`, `tasks/E7-content-mods/l-editor-edit/NOTES.md`.

## Goal
The editor shows a character's frames with the team's art and edits them: pencil, eraser, fill, picker, undo/redo, zoom; edits a
character's five colours and the emblem; exports the team's PNG template and imports it back (conflicts listed); Save writes the
art into the mod.

## Context
Part of E7 order step 8 (graphics); custom teams play only in the new modes, drawn by the T358 image.

## Read first
- `src/Game.Core/Sprites/T358SpriteImage.cs`, `src/Game.Presentation/Modern/T358Players.cs`.

## Steps
1. Graphics tab; 2. tools and undo; 3. colours and emblem; 4. export/import; 5. save.

## Do not
- No ROM-derived images in the repository.

## Verify
```
python scripts/task.py test Game.Content.Tests "TeamArt"
```

## Done when
- [x] A new team's heads, colours and emblem can be drawn, saved and seen in a match.
