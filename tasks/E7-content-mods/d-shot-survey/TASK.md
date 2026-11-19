---
id: E7.d
title: Survey: special shots as data (trajectory description)
status: deferred
estimate: 60m
depends: E7.c
scope: research/notes/SPECIAL_SHOTS.md; tasks/E7-content-mods/d-shot-survey/
owner:
needs: rom
---

# E7.d Survey: special shots as data (trajectory description)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`research/notes/SPECIAL_SHOTS.md`: for every classic special shot, the movement handler(s) in Core that implement it, the parameters and tables they use, and a proposed JSON trajectory language that expresses all of them bit-exactly (phases, speeds, curves, height, events), with a list of shots that need a native handler.

## Context
In the original a special shot is code (ball movement handlers `src/Game.Core/Movements/Ball/*`, player handlers). The language is accepted only if each classic shot written in it reproduces the handler bit for bit (to be proven by the implementation leaves this survey creates).

## Read first
- `src/Game.Core/Movements/` (all ball handlers), `research/notes/BALL_CONTACT_AND_SHOT.md`

## Steps
1. Table of shots → handlers → parameters.
2. Language proposal with examples for three different shots.
3. Implementation leaves (card format): interpreter, one leaf per group of shots with a bit-exact equivalence test.

## Do not
- No code.

## Verify
```
python scripts/tasks.py --check
```

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E7.d: <summary>`.
