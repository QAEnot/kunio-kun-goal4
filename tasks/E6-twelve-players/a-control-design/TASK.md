---
id: E6.a
title: Survey and design: one human per player
status: deferred
estimate: 60m
depends: E5.a
scope: research/notes/TWELVE_PLAYERS.md; tasks/E6-twelve-players/a-control-design/
owner:
needs: rom
---

# E6.a Survey and design: one human per player

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`research/notes/TWELVE_PLAYERS.md`: how the original decides which player a pad controls (RAM fields, routines, AI hand-over), the minimal deterministic extension for 12 humans (rules for switching, AI for empty slots), the changes to Core it needs (as an optional mode, classic untouched) and the implementation leaves.

## Context
Developer's decision (2026-11-27, `docs/EXECUTION_PLAN.md`): One human per footballer. Free and disconnected places are played by the AI. Position and formation changes are server commands applied at a given step (pause or half time only); the pad → footballer mapping is match state and hashed. Every client simulates all 12 inputs. First establish from the ROM and T358 how a position relates to the object index (E12.e, E7.c).

Read `research/notes/CONTROL_MODEL.md` and `KICKOFF_INPUT.md` first: they describe the existing control model.

Position = slot, object = team + 2 x slot, character = `$0532`, goalkeeper = slot 5: `research/notes/T358-LINEUP.md` (E12.e).

## Read first
- `research/notes/CONTROL_MODEL.md`, `research/notes/KICKOFF_INPUT.md`, `src/Game.Core/ClassicPadRouter.cs`, `ClassicInputDispatcher.cs`

## Steps
1. Describe the original model with ROM addresses. 2. Propose the extension. 3. Create leaves (card format).

## Do not
- No code.

## Verify
```
python scripts/tasks.py --check
```

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E6.a: <summary>`.
