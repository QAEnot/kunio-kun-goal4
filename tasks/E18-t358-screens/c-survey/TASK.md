---
id: E18.c
title: Survey: compare client screens with T358 and split into one leaf per screen
status: in-progress
estimate: 60m
depends: E18.a, E18.b
scope: tasks/E18-t358-screens/
owner: claude
assignee: claude
needs: rom, user
---

# E18.c Survey: compare client screens with T358 and split into one leaf per screen

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A per-screen list of differences between the client and T358 (sprites present or missing, their positions, text
positions, frames, backgrounds, palettes) and new leaves `E18.e`, `E18.f`, ... (one screen or a group of small
screens each, at most 60 minutes), with the data source for every element (original CHR, the T358 sheets in the
pack, or a new pack asset).

## Context
E18 `GROUP.md`. Captures: E18.a (`artifacts/t358/screens/`), E18.b (`artifacts/client/screens/`). `E18.d` (characters
on the menu screens, ex-E14.s) is a draft: rewrite or split it from the findings.

## Read first
- E18.a and E18.b `NOTES.md`; the two capture folders.
- `research/notes/T358-SPRITES.md` (sheets, the type-6 objects of 02/83), `godot/Scripts/Ui/VersusArt.cs` (how E14.q
  draws hack objects from the pack).

## Steps
1. Put each pair side by side; write the differences into `NOTES.md` as a table per screen.
2. For each hack element not yet in the pack, say how to get it (bank, record, the extractor that should add it).
3. Show the table to the developer; ask about anything that is behaviour and not picture.
4. Create the leaves (card format, disjoint scopes, `assignee: claude`), run `python scripts/tasks.py --check`.

## Do not
- Do not change code.

## Verify
`python scripts/tasks.py --check` passes; the developer agreed with the list.

## Done when
- [ ] Differences table for every screen in `NOTES.md`; leaves created; E18.d re-scoped.
- [ ] `status: done`, owner cleared, committed with `E18.c: …`.
