---
id: E20.a
title: Design: a match's kits shared with every client (option b), chosen from pack and mod kit files
status: deferred
estimate: 60m
depends: E5.e
scope: tasks/E20-kit-colours/
owner:
assignee:
needs: user
---

# E20.a Design: a match's kits shared with every client (option b), chosen from pack and mod kit files

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A design in `NOTES.md`, agreed with the developer, for kits that every client of a match draws alike, and the leaves
that implement it (at most 60 minutes each, `assignee:` set by the coordinator).

## Context
E20 `GROUP.md` (developer's decisions of 2026-12-08). Kits are presentation (E16.a); packs may differ in presentation
between peers (`docs/NETPLAY.md` §1), so the kit data itself, not only a name, may have to travel with the match
settings. Today a pack set has one kit per team and keeper flag.

## Read first
- `tasks/E16-player-palettes/a-*/NOTES.md`, `docs/CONTENT_PACKS.md` §3.14.
- `src/Game.Presentation/Modern/SpritePalettes.cs` (`Kit`, `KitRole`, `KitColour`), `src/Game.Content/Kits/KitFile.cs`.
- `src/Game.Core/Flow/MatchConfig.cs`; `docs/NETPLAY.md` (lobby, match settings).

## Steps
1. Answer with numbers: how a kit is named and selected (several kits per team in kit files? a kit id per team in the
   match settings?); who chooses (captain, host); the wire form (kit id only, or the 8 roles × 2 (keeper) colours,
   size in bytes); what happens when a client lacks the kit (use the sent colours); clash of similar colours.
2. Ask the developer the open questions and record the answers.
3. Create the leaves (likely: kit file variants and ids; kits in the match settings and lobby; client applies the
   match's kits; tests) and run `python scripts/tasks.py --check`.

## Do not
- Do not change code. Do not put kits into the gameplay hash.

## Verify
`python scripts/tasks.py --check` passes; the developer agreed with the design.

## Done when
- [ ] Design with numbers in `NOTES.md`; developer's answers recorded; leaves created.
- [ ] `status: done`, owner cleared, committed with `E20.a: …`.
