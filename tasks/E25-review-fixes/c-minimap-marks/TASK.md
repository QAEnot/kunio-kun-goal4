---
id: E25.c
title: Minimap: small digits, hidden objects not marked
status: todo
estimate: 40m
depends: E25.b
scope: src/Game.Presentation/Modern/Hud.cs; tests/Game.Presentation.Tests/Modern/HudTests.cs; tasks/E25-review-fixes/c-minimap-marks/
owner:
assignee: claude
needs: 
---

# E25.c Minimap: small digits, hidden objects not marked

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
The humans' numbers on the minimap are 3 x 5 digits in a one-pixel outline (developer 2026-12-15: smaller). An object
the ROM does not draw (animation & $7F = $7F, 07:EBBF/EBA3) gets no mark (penalty mode showed the benched players).

## Verify
```
python scripts/task.py test Game.Presentation.Tests "HudTests"
```

## Done when
- [ ] Tests pass; `NOTES.md` written; `status: done`, owner cleared, committed with `E25.c: …`.
