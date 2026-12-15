---
id: E27.f
title: Core per-match super table (chain, subtype, physics, timer, script by id; custom ids from $31; classic byte-equal)
status: done
estimate: 90m
depends: E27.e
scope: src/Game.Core/; tests/Game.Core.Tests/; docs/CONTENT_PACKS.md; docs/DECISIONS.md; research/notes/SHOT_DATA.md; tasks/E27-editor-review/
owner:
assignee: claude
needs: rom
---

# E27.f Core per-match super table

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`, `research/notes/SHOT_DATA.md` §1, §2, §6,
`docs/CONTENT_PACKS.md` §3.6 "Custom supers", `tasks/E27-editor-review/e-custom-super-design/NOTES.md`.

## Goal
Core reads a super's next link, subtype, physics, timer and ball script from a per-match `SuperTable` (classic rows from the ROM and
T358's links under the Hack rule; custom rows from $31 with their own physics bytes and a script built from frame steps). Without custom
rows every match is byte-equal to today (all ROM-equality and trace tests pass unchanged).

## Context
- Reads to move (SHOT_DATA.md §6): `ClassicShot.SuperPhysics`, `NextSuper`, `Animate`; `ShotPreview.Link`/`Run` use the same table.
- The classic physics come from the subtype's rows (04:BD4A/BD4B/BD5E by `$0510`); a custom id takes its own bytes, its `class` is the
  subtype. The rebound (`$050F` = 3 → $10, subtype 4) stays classic.
- `ClassicAnimationScript.Run` reads the script through a ROM pointer: add a source for a custom script (same commands, same RAM effects
  on `$74/$87/$94`, `$FF` → the end handler).
- The table lives with the match state like `T358Supers` / `TeamRecord` (`ClassicStepState`); snapshots/rollback must carry it
  (netplay saves state).

## Steps
1. `SuperTable` (rows 0-$7F: next, subtype, scale, vertical speed, timer, script) built from the ROM (+ the rule) and a list of
   `CustomSuper`s (phases) → ids from $31 (allocation order: side 0 characters 0-5, side 1; one id per phase; shared supers once).
2. `ClassicShot` reads it when present; the TeamRecord's super of a character with a custom super is its first phase's id.
3. Custom script bytes from frame steps; interpreter source abstraction.
4. Tests: classic rows equal the ROM/T358 tables for every id of both rules; a match with no custom super is byte-equal (existing tests);
   a custom super with 2 phases runs in `ShotPreview` (subtype, vertical speed and timer as given, loops, ends), its frames come from the
   built script; ids allocated as specified.

## Do not
- Do not change any classic value or the order of RAM writes for classic ids.

## Verify
`python scripts/task.py test Game.Core.Tests "Shot|Super|TeamRecord|Rom"` and the trace/ROM-equality filter the epic uses.

## Done when
- [ ] Table + custom rows + script source, tests, `NOTES.md`.
