---
id: E7.g
title: Template for custom team sprites, and the choice of sprite system for mods
status: deferred
estimate: 60m
depends: E4.3.x, E7.f
scope: research/notes/SPRITE_TEMPLATE.md; tasks/E7-content-mods/g-sprite-template/
owner:
assignee: claude
needs: user
---

# E7.g Template for custom team sprites, and the sprite system for mods

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`docs/CONTENT_PACKS.md` §3.7 and `tasks/E7-content-mods/f-graphics/TASK.md`.

## Goal
Modders get a drawing template for a new team's players: a sheet with every animation frame of a player at its real
size, with the anchor point, frame id and colour limits, plus a written decision on how custom sprites are drawn.

## Context
Requested by the developer (2026-11-19) together with E4.3.x. Graphics are presentation only: hitboxes and movement
come from Core, so custom sprites never change gameplay (presentation hash only, allowed in netplay).
Two possible systems (decision by the developer; "not critical yet"):
- **A. Classic (NES) system.** Players are metasprites of 8×8 CHR tiles from the OAM builder 04:8031 (E4.3.g), 3
  colours + transparent per sprite palette, tiles shared between frames and teams, CHR banks of 1 KiB, flicker and
  8 sprites per line. Pros: the renderer does not change, the look stays authentic, packs stay small. Cons: hard to
  draw for (tile reuse, 3 colours), new teams must fit free CHR space.
- **B. Frame-based system.** Each animation frame of a character is one image (any size up to a limit, full RGBA),
  keyed by the original frame id and drawn at the frame's anchor; the classic metasprite of that frame is replaced
  whole. Pros: simple for artists, no colour or tile limits, can coexist with A (frames without an image fall back to
  the classic tiles). Cons: a second sprite renderer, a frame-id map to survey, more pack data, the NES look is
  optional.
Proposal of the coordinator: keep A for the classic pack, add B as the mod path (fallback to A per frame), with an
option to disable flicker / the sprite limit in B.

## Read first
- `src/Game.Presentation/Port/ClassicSpriteOam.cs` (how frames become OAM entries), `research/notes/PRESENTATION.md`.

## Steps
1. Survey the player animation frames: ids, tile layout, anchors, palettes (from the OAM builder tables).
2. Write `research/notes/SPRITE_TEMPLATE.md`: frame list, template sheet layout (grid, anchor marks, frame ids,
   palette swatches), limits for A and B, the decision, and the pack format fields for §3.7.
3. Create leaves: a tool that renders the template sheet from the user's pack (locally, ROM-derived, never committed),
   an importer/validator, and the renderer change for B if chosen.

## Do not
- No ROM-derived images in the repository (the template sheet is generated locally from the pack).

## Verify
```
python scripts/tasks.py --check
```

## Done when
- [ ] Developer decision (A, B, or both) recorded in `NOTES.md`.
- [ ] `SPRITE_TEMPLATE.md` written; implementation leaves created in card format.
- [ ] `status: done`, owner cleared, committed with `E7.g: …`.
