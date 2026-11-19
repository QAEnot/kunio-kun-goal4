---
id: E7.b
title: Content pack loader and validator
status: done
estimate: 60m
depends: E7.a, E8.b
scope: src/Game.Content/Packs/; src/Game.Content/Game.Content.csproj; tests/Game.Content.Tests/Packs/; docs/CONTENT_PACKS.md; tasks/E7-content-mods/b-pack-loader/
owner:
assignee: claude
needs: 
---

# E7.b Content pack loader and validator

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`ContentPack.Load(string path)` reads a pack folder (and the zip form) per `docs/CONTENT_PACKS.md`, validates the manifest and hashes, applies mods in order, and builds a sparse `ClassicPrgRom` (E8.b).

## Context
Synthetic packs in the tests (no ROM bytes) cover the validation rules; the ROM-backed round trip is tested in E8.c.

## Read first
- `docs/CONTENT_PACKS.md`, `src/Game.Core/ClassicPrgRom.cs` (`FromRanges`)

## Steps
1. `src/Game.Content/Packs/ContentPack.cs`, `PackManifest.cs`, `PackValidationException.cs` (System.Text.Json).
2. Tests with synthetic packs written to a temp folder: valid pack loads; wrong hash, missing file, unknown format version,
   overlapping ranges, mod requiring a missing base → each throws with a clear message.

## Do not
- Do not commit any pack content derived from the ROM.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: the whole solution passes with the same counts as before plus your new tests.

## Done when
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E7.b: <summary>`.
