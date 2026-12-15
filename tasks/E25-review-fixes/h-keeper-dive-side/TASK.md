---
id: E25.h
title: Keeper bug: a human keeper's dive follows up/down held
status: done
estimate: 45m
depends: E25.g
scope: src/Game.Core/ClassicPadRouter.cs; tests/Game.Core.Tests/ClassicPadInputTests.cs; tasks/E25-review-fixes/h-keeper-dive-side/
owner:
assignee: claude
needs: 
---

# E25.h Keeper bug: a human keeper's dive follows up/down held

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
04:B4C9 stores a rule's action at B721 and returns, so the angle `$04B0+X` is set from the d-pad (B712, table 04:B727)
only when no rule matched. A keeper's A+B dive (actions $28/$29, $3E/$3F, $52/$54, research/notes/AI.md) then jumps
by a stale angle: the original's "keeper bug" (developer 2026-12-15: fix it). In a match with rules, when a rule
gives a keeper ($0A/$0B) one of those actions and up or down is held, `$04B0+X` := B727[`$1D` & $0C] ($00 up, $80 down,
as the AI's dive 03:8A27 sets it). The classic mode stays the ROM's.

## Verify
```
python scripts/task.py test Game.Core.Tests "ClassicPadInputTests"
```

## Done when
- [ ] The ROM differential router test still passes (no rules); a new test checks the rules path.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.h: …`.
