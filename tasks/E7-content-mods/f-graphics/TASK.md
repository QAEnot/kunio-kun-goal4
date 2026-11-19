---
id: E7.f
title: Survey and split: editable graphics (CHR ↔ indexed PNG, palettes)
status: deferred
estimate: 45m
depends: E7.a
scope: research/notes/GRAPHICS_PACKS.md; tasks/E7-content-mods/f-graphics/
owner:
needs: 
---

# E7.f Survey and split: editable graphics (CHR ↔ indexed PNG, palettes)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`research/notes/GRAPHICS_PACKS.md` defines how pack graphics are edited: CHR banks exported to indexed PNG sheets with their palettes, re-imported with validation (4 colours per tile, sizes), team palette swaps, field graphics; and creates the implementation leaves (export tool, import, loader).

## Context
The classic renderer reads CHR through the MMC3 banks, so edited graphics stay in CHR layout and the renderer does not change.

## Read first
- `src/Game.Presentation/Ppu/PpuState.cs`, `research/notes/PRESENTATION.md`

## Steps
1. Write the note; 2. create leaves (card format).

## Do not
- No code.

## Verify
```
python scripts/tasks.py --check
```

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E7.f: <summary>`.
