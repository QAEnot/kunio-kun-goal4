---
id: E7.h
title: Format: team, character and super files, team registry and hide list (CONTENT_PACKS.md §3.5/§3.6)
status: todo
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
E7.c (TEAM_DATA.md) and E7.d (SHOT_DATA.md) list the fields. The developer's answers in E7.c/E7.d NOTES.md decide series
membership and group fields. The old placeholder rule "every field maps to one classic slot" is replaced by the record.

## Read first
- `research/notes/TEAM_DATA.md` §3-§4, `research/notes/SHOT_DATA.md`, `docs/CONTENT_PACKS.md` §2-§6.

## Steps
1. Replace §3.5 with the `team` schema: id, names (RU/EN), behaviour fields, team rows, `characters[12]`, art references
   (sprite sheet, emblem, flag, faces) as files of the pack; ranges and errors (`InvalidValue`, never clamped).
2. Replace §3.6 with the super fields (pick from classic ids; parameters as E7.d decides).
3. New §: registry order, id rules, deletion = the mod is removed; hide = client setting `hiddenTeams`; netplay: a team is
   playable only if all peers have its pack (hash), E7.m.
4. Example files: one classic team written in the format (values from the ROM rows are not committed: placeholders).

## Do not
- Do not write loader code (E7.j). Do not commit ROM values.

## Verify
- `python scripts/tasks.py --check` clean; the schema covers every TEAM_DATA.md §3 field.

## Done when
- [ ] §3.5, §3.6 and the registry section written; NOTES.md lists decisions.
