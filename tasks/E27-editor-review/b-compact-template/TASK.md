---
id: E27.b
title: Compact art template (v2): one shared block, per character only its distinct heads
status: done
estimate: 90m
depends: E27.a
scope: src/Game.Content/Teams/TeamArtSheet.cs; tests/Game.Content.Tests/Teams/; godot/Scripts/TeamEditor/ArtEditorView.cs; research/notes/SPRITE_TEMPLATE.md; docs/CONTENT_PACKS.md; tasks/E27-editor-review/b-compact-template/
owner:
assignee: claude
needs: rom
---

# E27.b Compact art template

Before you start: read `research/notes/SPRITE_TEMPLATE.md`, `src/Game.Content/Teams/TeamArtSheet.cs`, `tasks/E27-editor-review/GROUP.md`
(the survey).

## Goal
Item 4: the exported PNG holds one reference block of the shared parts (bodies) and, per character, only its distinct head
compositions (26, mirrors folded), so the file is several times smaller; import reads it back to the same art.

## Steps
1. `TeamArtSheet`: group the frames with heads by head composition (head tiles by `HeadOffset`, flips, offsets relative to the
   head's corner; a mirrored composition folds into its first one). The representative is the first frame using it.
2. Layout v2: a shared block (the representatives with the bodies and the first character's heads, labelled, locked: index 128+s,
   heads drawn dimmed in a locked index) once; then per character one row of head cells (the head pieces only, anchored as in the
   frame) with the character's colours; the emblem block. Label with the frame ids of the composition's first frame.
3. Import v2 by the same ownership rules (conflicts between compositions that share a tile); the v1 template (864 x 4672) is still
   imported (detected by size).
4. Tests: export → import round trip equals the art (every classic team); one changed head pixel changes every frame drawing that tile;
   a v1 file still imports; the v2 file is at least 4x smaller in pixels.
5. SPRITE_TEMPLATE.md and CONTENT_PACKS.md describe v2.

## Verify
`python scripts/task.py test Game.Content.Tests "TeamArtSheet"`; editor export/import by hand once.

## Done when
- [ ] v2 export/import, v1 import kept, tests, docs, `NOTES.md`.
