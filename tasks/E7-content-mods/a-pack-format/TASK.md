---
id: E7.a
title: Content pack format specification
status: done
estimate: 60m
depends: 
scope: docs/CONTENT_PACKS.md; tasks/E7-content-mods/a-pack-format/
owner:
assignee: claude
needs: 
---

# E7.a Content pack format specification

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`docs/CONTENT_PACKS.md` defines the content pack: directory layout (and a zip form), `manifest.json` schema with versioning, the file kinds (PRG/CHR ranges, palettes, team and player JSON, shot JSON, graphics, NSF music, sound effects), load order and override rules for mods, validation and hashing.

## Context
Decisions to respect: the classic pack holds the byte ranges the code reads (E8); mods override data by replacing table content (JSON → bytes in the table layout) or graphics/music files; Core stays deterministic (every peer in netplay must load identical packs: the spec needs a pack hash that the lobby compares).

## Read first
- `docs/EXECUTION_PLAN.md` "Roadmap 2026-11", `research/notes/ROM_DATA.md` (if E8.a is done)
- `src/Game.Content/` (existing content code)

## Steps
1. Write the spec with: folder layout example; `manifest.json` fields (`format` = 1, `id`, `name`, `version`, `kind`
   base|mod, `requires`, `files` with SHA-256), JSON Schema snippets for each JSON kind (team, player, shot: placeholders
   with "defined by E7.c/E7.d" where research is pending), override order, the pack hash definition, error cases.
2. List open questions at the end (things E7.c/E7.d must answer).

## Do not
- Do not write code.

## Verify
```
python scripts/tasks.py --check
git diff --check
```
And a self-review: every file kind in requirement 6 is covered.

## Done when
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E7.a: <summary>`.
