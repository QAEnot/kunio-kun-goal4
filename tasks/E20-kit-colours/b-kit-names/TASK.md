---
id: E20.b
title: Content: named kit variants per team in kit files
status: done
estimate: 60m
depends: E20.a
scope: src/Game.Content/Kits/; src/Game.Content/Packs/; tests/Game.Content.Tests/; docs/CONTENT_PACKS.md; tasks/E20-kit-colours/b-kit-names/
owner:
assignee: claude
needs: 
---

# E20.b Content: named kit variants per team in kit files

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Kit file entries take an optional `name`; a team can offer several kits; the resolved content lists a team's kits (default first).

## Context
E20.a NOTES §1. Today `KitEntry` is keyed by (team, keeper) and merged role by role in load order (E16.a).

## Read first
- `tasks/E20-kit-colours/a-design/NOTES.md` §1.
- `src/Game.Content/Kits/KitFile.cs`, `ContentPack.cs` (`ResolvedContent.Kits`).
- `docs/CONTENT_PACKS.md` §3.14.

## Steps
1. `KitEntry.Name` ("" = default); parse `name` (1-16 chars `a-z0-9-`, else `InvalidValue`); key (team, keeper, name) once per file; limit 224 entries.
2. Merge across packs by (team, keeper, name), role by role, in load order (as today for the unnamed key).
3. `ResolvedContent.KitNames(team)` (default first, then by first appearance) and `KitOf(team, keeper, name)` (a missing keeper kit falls back to the default keeper kit).
4. Docs §3.14: the `name` field, the limits, the merge; tests in `KitFileTests`, `ContentPackTests`.

## Do not
- Do not edit files outside `scope:`.
- Do not put kits into the gameplay hash or into `MatchConfig`.

## Verify
```
python scripts/task.py test Game.Content.Tests "Kit|ContentPack"
```
Expected: the kit file tests pass; old files load unchanged.

## Done when
- [ ] Kit file entries take an optional `name`; a team can offer several kits; the resolved content lists a team's kits (default first).
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E20.b: …`.
