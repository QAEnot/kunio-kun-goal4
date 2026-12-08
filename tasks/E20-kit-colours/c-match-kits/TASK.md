---
id: E20.c
title: Presentation: match kits per side (wire form), side kits in SpritePalettes, clash rule
status: done
estimate: 60m
depends: E20.a
scope: src/Game.Presentation/Modern/; tests/Game.Presentation.Tests/; tasks/E20-kit-colours/c-match-kits/
owner:
assignee: claude
needs: rom
---

# E20.c Presentation: match kits per side (wire form), side kits in SpritePalettes, clash rule

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`MatchKits` holds the four kits of a match by side (field, keeper) with names and a canonical 128-byte form; `SpritePalettes` draws by side when set; the clash rule picks the guest kit.

## Context
E20.a NOTES §2-3. Kits are keyed by team today, so a team playing itself cannot be told apart.

## Read first
- `tasks/E20-kit-colours/a-design/NOTES.md` §2, §3.
- `src/Game.Presentation/Modern/SpritePalettes.cs` (`Kit`, `KitColour`, `KitOf`, `TeamOf`).
- ROM: 05:BDB0 and the team table it reads (05:BDD6) for the default shirt colour.

## Steps
1. `MatchKits`: 4 kits, 2 names; `Write`/`Read` (4 B per role, 32 per kit, 128 + names; `Read` rejects non-canonical bytes).
2. `SpritePalettes.SetMatchKits(MatchKits?)`: when set, object o takes side o & 1 (keeper: o >= 10) instead of its team.
3. Confirm the default shirt colour per team from the ROM (05:BDB0, 05:BDD6) and write `KitClash.Resolve`: clash when every RGB channel differs by < 48; the guest takes its first non-clashing named kit, else shirt and shorts darkened to 5/8.
4. Tests: round trip and rejected bytes; the same team on both sides with different side kits (field frames, pixel counts per side); clash cases (same kit, near colours, named fallback, darkened).

## Do not
- Do not edit files outside `scope:`.
- Do not put kits into the gameplay hash or into `MatchConfig`.

## Verify
```
python scripts/task.py test Game.Presentation.Tests "Kit|MatchKits|Clash"
```
Expected: all pass; default kits still give the frames of before.

## Done when
- [ ] `MatchKits` holds the four kits of a match by side (field, keeper) with names and a canonical 128-byte form; `SpritePalettes` draws by side when set; the clash rule picks the guest kit.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E20.c: …`.
