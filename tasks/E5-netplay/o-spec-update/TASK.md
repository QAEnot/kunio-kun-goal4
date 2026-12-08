---
id: E5.o
title: Update NETPLAY.md for MatchConfig, rules, pauses, breaks, series and the 12-pad step
status: done
estimate: 60m
depends: E6.a
scope: docs/NETPLAY.md; tasks/E5-netplay/o-spec-update/
owner:
assignee: claude
needs:
---

# E5.o Update NETPLAY.md for MatchConfig, rules, pauses, breaks, series and the 12-pad step

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`docs/NETPLAY.md` describes the netplay of the current game: start from `MatchConfig` + seed, the snapshot of `ClassicMatch`,
match rules, pause, held half breaks, the minibattle series and its menus, controller commands and the 12-pad step (E6).

## Context
The spec (E5.a, 2026-11-19) predates E13-E18 and E6.a: it starts matches from `ClassicMatchOptions`, treats the 2 KiB RAM as the
snapshot and has no pause, break, series or captain. The E5 leaves are paused until it is updated.

## Read first
- `docs/NETPLAY.md`, `docs/EXECUTION_PLAN.md` (2026-11-27, 2026-12-01), `research/notes/TWELVE_PLAYERS.md`.
- `src/Game.Core/Flow/MatchConfig.cs`, `MatchStarter.cs`, `MatchRules.cs`, `PauseFlow.cs`, `Series.cs`, `src/Game.Core/ClassicMatch.cs`.

## Steps
1. Rewrite the sections that changed; keep transport, handshake and timing where still valid.
2. Map the E5 leaves to the new spec (section "Implementation leaves").

## Do not
- Do not edit files outside `scope:`.
- No code.

## Verify
```
python scripts/tasks.py --check
```
Expected: no new warning.

## Done when
- [ ] `NOTES.md` written (files, decisions, open questions, handoff).
- [ ] `status: done`, owner cleared, committed with `E5.o: …`.
