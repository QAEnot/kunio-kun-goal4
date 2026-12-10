---
id: E7.h
title: Format: team, character and super files, team registry and hide list (CONTENT_PACKS.md §3.5/§3.6)
status: done
estimate: 60m
depends: E7.c, E7.d
scope: docs/CONTENT_PACKS.md; tasks/E7-content-mods/h-team-format/
owner:
assignee: claude
needs: 
---

# E7.h Format: team, character and super files, team registry and hide list (CONTENT_PACKS.md §3.5/§3.6)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`, `tasks/E7-content-mods/GROUP.md`.

## Goal
CONTENT_PACKS.md §3.5 and §3.6 define the `team` file (all `TeamRecord` fields of TEAM_DATA.md §3, 12 characters, graphics
references) and the super fields of SHOT_DATA.md, the stable team id `<pack id>/<team id>`, the registry (base pack teams + mod
teams in load order, never replacing) and the hide list (client setting, not pack data).

## Context
E7.c (TEAM_DATA.md) and E7.d (SHOT_DATA.md) list the fields. Developer (2026-12-10, docs/DECISIONS.md): custom teams in every mode
incl. the series; group-derived values (stadium, weather odds, music, AI set) are own fields with a classic group as default;
supers/faces/poses per character; supers are picked from existing ids only (composed supers deferred). The old placeholder rule "every field maps to one classic slot" is replaced by the record.

## Read first
- `research/notes/TEAM_DATA.md` §3-§4, `research/notes/SHOT_DATA.md`, `docs/CONTENT_PACKS.md` §2-§6.

## Steps
1. Replace §3.5 with the `team` schema: id, names (RU/EN), behaviour fields, team rows, `characters[12]`, art references
   (sprite sheet, emblem, flag, faces) as files of the pack; ranges and errors (`InvalidValue`, never clamped).
2. Replace §3.6: a character's super = an existing id (0-$30) and its power; composed supers are reserved for a later format.
3. Series: how custom teams join the opponent list and the progress record (more than 12 opponents; save format).
4. New §: registry order, id rules, deletion = the mod is removed; hide = client setting `hiddenTeams`; netplay: a team is
   playable only if all peers have its pack (hash), E7.m.
5. Example files: one classic team written in the format (values from the ROM rows are not committed: placeholders).

## Do not
- Do not write loader code (E7.j). Do not commit ROM values.

## Verify
- `python scripts/tasks.py --check` clean; the schema covers every TEAM_DATA.md §3 field.

## Done when
- [x] §3.5, §3.6 and the registry section written; NOTES.md lists decisions.
