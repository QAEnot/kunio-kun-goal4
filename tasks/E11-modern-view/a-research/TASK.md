---
id: E11.a
title: Research: field background streaming, OAM builder, camera limits
status: done
estimate: 60m
depends: E4.12
scope: research/notes/MODERN_VIEW.md; tasks/E11-modern-view/c-all-sprites/TASK.md; tasks/E11-modern-view/d-widescreen-view/TASK.md; E11-modern-view/a-research/
owner:
assignee: claude
needs: rom
---

# E11.a Research: field background streaming, OAM builder, camera limits

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A note `research/notes/MODERN_VIEW.md` with ROM evidence of the three things E11.b-d need.

## Context
The classic background is a 2-name-table window that the game fills column by column as the camera moves. Only
the 256 visible pixels (plus a margin) exist at any time. Sprites are built into the OAM buffer $0200 by the main
code for the objects inside the 256-pixel window, with a rotation when there are more than 64 sprites. A wider view
needs:
- the whole field's tiles;
- every object's sprites with a wider culling window;
- the camera limits.

## Read first
- `src/Game.Presentation/ClassicPresentation.cs`, `src/Game.Presentation/Ppu/*` (what the presentation knows).
- Core's camera (`ClassicCamera`, $EC..$EF) and the screen-load/VRAM queue code (`ClassicVramFlush`, `ClassicScreenLoad`).
- `research/notes/PRESENTATION.md`; `python research/tools/asm.py` for the routines found.

## Steps
1. Find the routine that queues a new background column (or row) when the camera moves, and its source data (metatiles, map per field/ground). Record the field width and height in tiles, and what lies beyond the touch lines and goal lines.
2. Find the OAM builder: entry, the culling test (screen X window), the 64-sprite limit, the rotation order (which RAM byte rotates), the per-object metasprite tables and palette attributes.
3. Record the camera's clamp ($EC..$EF limits) and the original visible field height (status bar rows, raster split line).
4. Write `MODERN_VIEW.md`: addresses, tables, sizes, open questions; for each item say whether a presentation-only re-run of the ported code is possible.

## Do not
- Do not change Core or the presentation in this task.

## Verify
The note cites ROM addresses; `python scripts/tasks.py --check` shows no new warning.

## Done when
- [x] Field size, column builder, OAM builder, culling, rotation and camera limits documented with addresses.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E11.a: …`.
