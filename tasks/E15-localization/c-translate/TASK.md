---
id: E15.c
title: Translate all texts: menus, teams, match messages, results
status: todo
estimate: 60m
depends: E15.b, E14.g
scope: packs/; tasks/E15-localization/c-translate/; E15-localization/c-translate/
owner:
assignee: claude
needs: rom
---

# E15.c Translate all texts: menus, teams, match messages, results

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Every player-facing text has a Russian and an English entry: menus, team and player names, in-match messages (goal, half time, etc.), results, Options.

## Context
In-match messages drawn by the original code (tiles from the ROM) are replaced by the modern view's text where E11/E14 draw them.

## Read first
- E12.b/d notes (texts of T358); the original's text tables (E3 screens).

## Steps
1. Collect all ids; write `ru.json` and `en.json`; a check that both languages have every id.

## Do not
- Do not copy a third-party translation without permission.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [ ] Both languages complete.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E15.c: …`.
