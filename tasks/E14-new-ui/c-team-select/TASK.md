---
id: E14.c
title: Team select: autoban, two scrolling lists, series score, used teams
status: done
estimate: 60m
depends: E14.b, E13.c
scope: godot/Scripts/Ui/TeamSelect.cs; godot/Scenes/Ui/TeamSelect.tscn; E14-new-ui/c-team-select/
owner:
assignee: claude
needs: rom
---

# E14.c Team select: autoban, two scrolling lists, series score, used teams

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Team select as on `fZknLew5Uy`/`Nu6Io5fpAs`: header (mode, n vs n), autoban question, then each side scrolls its national team list; the series score; the team sprites at the bottom; used and banned teams cannot be chosen.

## Context
Developer (2026-12-01): A picks the team, then the field players' colours (left/right shirt, up/down shorts), A, then the goalkeeper's colours (same), A = ready; the other captain does the same; then maybe one more A from the first captain.

Developer's answers of 2026-12-01 (`docs/EXECUTION_PLAN.md`) override the text below where they differ: autoban with a number; used teams are red but selectable; SELECT on this screen opens the minibattle statistics editor (mark teams unavailable, set the score).

Rules in `Series` (E13.c). Team names come from the string tables (E15).

## Read first
- E13.c; screenshots.

## Steps
1. Two independent cursors (pads of each team); the Teams/Statistics tabs as on `Nu6Io5fpAs` (statistics content from E12.b).
2. Smoke with synthetic input.

## Do not
- No rules in the UI: call `Series`.

## Verify
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes.

## Done when
- [x] Team select works with autoban and series.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E14.c: …`.
