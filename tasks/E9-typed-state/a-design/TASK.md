---
id: E9.a
title: Survey and design: typed state with a RAM adapter
status: deferred
estimate: 60m
depends: 
scope: research/notes/TYPED_STATE.md; tasks/E9-typed-state/a-design/
owner:
needs: 
---

# E9.a Survey and design: typed state with a RAM adapter

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`research/notes/TYPED_STATE.md`: the field map from RAM addresses to typed members (by subsystem), the adapter design (views over the 2 KiB array vs copies), the migration order, performance budget, and the implementation leaves.

## Context
Constraints: zero behaviour change; determinism; rollback snapshots stay cheap; `research/notes/RAM_MAP.md` is the starting point.

## Read first
- `research/notes/RAM_MAP.md`, `src/Game.Core/ClassicRam.cs`, a few large Core classes (`ClassicAiTeam.cs`, `ClassicMatchStep.cs`)

## Steps
1. Field map; 2. adapter design with a prototype sketch in the note (no code in src); 3. leaves.

## Do not
- No code in src.

## Verify
```
python scripts/tasks.py --check
```

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E9.a: <summary>`.
