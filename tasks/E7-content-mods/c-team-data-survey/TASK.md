---
id: E7.c
title: Survey: team and player characteristics in the ROM, JSON schema
status: deferred
estimate: 60m
depends: E8.a
scope: research/notes/TEAM_DATA.md; tasks/E7-content-mods/c-team-data-survey/
owner:
needs: rom
---

# E7.c Survey: team and player characteristics in the ROM, JSON schema

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`research/notes/TEAM_DATA.md` documents every ROM table that defines teams and players (stats, abilities, names, palettes, formations, AI parameters), how Core reads it, and a JSON schema for teams/players that maps 1:1 to those bytes; plus port leaves to implement JSON → table writing.

## Context
Deferred until M1 is done (plan order). Use `data/rom-ranges.json` readers to find the tables.

## Read first
- `research/notes/ROM_DATA.md`, `research/notes/AI.md`, `src/Game.Core/` readers of the team tables

## Steps
1. For each table: address, layout, value ranges, every reader with the effect of each value.
2. JSON schema with field names, units and allowed ranges; invalid values are rejected, never clamped silently.
3. Create implementation leaves (card format) under this folder.

## Do not
- No code.

## Verify
```
python scripts/tasks.py --check
```

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E7.c: <summary>`.
