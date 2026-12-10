---
id: E7.d
title: Survey: supers as data (which ids and parameters a team may set, trajectory view for the editor)
status: done
estimate: 60m
depends: E7.c
scope: research/notes/SHOT_DATA.md; tasks/E7-content-mods/d-shot-survey/
owner:
assignee: claude
needs: rom
---

# E7.d Survey: supers as data (which ids and parameters a team may set, trajectory view for the editor)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E7-content-mods/GROUP.md`.

## Goal
`research/notes/SHOT_DATA.md` says what a team's super is in data terms under both rules (Original: per team; Hack: per character
`$BE20/$BEF0`), which super ids are usable, which of their parameters are table data (chain `$8400`, physics `$8500`, timers
`$8580`, zone and height thresholds) and which are code, and how the editor can draw a super's trajectory (by running Core's
shot code on a scratch state, not by a separate model).

## Context
E23.a confirmed the chooser and the chains of T358 (`research/notes/T358-SUPERS.md`); `ClassicShot.cs` holds the original's
handlers. The rule of CONTENT_PACKS.md §3.6 stays: only what Core's integer code already does is moddable; format 1 lets a team
pick existing supers and, at most, edit table parameters shared by all teams (to be decided: per-team copies are new data).

## Read first
- `research/notes/T358-SUPERS.md`, `src/Game.Core/Flow/T358Supers.cs`, `src/Game.Core/ClassicShot.cs`.
- `research/notes/BALL_CONTACT_AND_SHOT.md`.

## Steps
1. Table of super ids: name (developer's names if known, ask), handler, chain, reachable under Original/Hack.
2. Per id: which bytes are parameters (physics row, timer, chain link) and whether other ids share them.
3. Decide with the developer: may a mod change shared physics rows (affects every team using that id) or only pick ids?
4. Trajectory preview: a helper that runs the shot from a fixed kick state for N frames and returns ball X/Y/Z per frame
   (design only; implemented with the editor, E7.k).
5. Draft the super JSON fields for E7.h.

## Do not
- Do not add a trajectory language or new handlers (format 1).
- Do not commit ROM bytes.

## Verify
- Every super id reachable in T358-SUPERS.md appears in the note.

## Done when
- [x] SHOT_DATA.md written; questions to the developer in NOTES.md.
- [x] Super fields drafted for E7.h.
