---
id: E25.d
title: Minibattle series keeps each side's kit over its matches
status: done
estimate: 30m
depends: E25.c
scope: godot/Scripts/Ui/Screens/TeamSelectView.cs; tasks/E25-review-fixes/d-series-kits/
owner:
assignee: claude
needs: 
---

# E25.d Minibattle series keeps each side's kit over its matches

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
After a match of a series (`Series.Games > 0`) the team select shows and starts each side (human or computer) with the
kit it wore last (`MatchKitChoice.Picks[side]`), whatever team it picks next (developer 2026-12-15). A computer side
keeps it unless it clashes with the other side.

## Verify
Client build and the client smoke (`task.py finish`).

## Done when
- [ ] Smoke passes; `NOTES.md` written; `status: done`, owner cleared, committed with `E25.d: …`.
