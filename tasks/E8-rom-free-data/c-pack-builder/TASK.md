---
id: E8.c
title: Pack builder tool: classic content pack from the developer's ROM
status: todo
estimate: 60m
depends: E8.b, E7.a, E4.6.a
scope: tools/Kunio.PackBuilder/; Kunio.sln; tests/Game.Content.Tests/PackBuilderTests.cs; tasks/E8-rom-free-data/c-pack-builder/
owner:
assignee: claude
needs: rom
---

# E8.c Pack builder tool: classic content pack from the developer's ROM

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`dotnet run --project tools/Kunio.PackBuilder -- <rom.nes> <out-dir>` writes the classic content pack in the format of `docs/CONTENT_PACKS.md` (E7.a): manifest, the PRG ranges of `data/rom-ranges.json`, CHR, and metadata; the pack loads into a sparse `ClassicPrgRom` (E8.b) that passes the same hash test.

## Context
The tool runs only on the developer's machine; its output goes to `artifacts/` (git-ignored) and is distributed separately. It must verify the ROM with `ClassicRomImage` (SHA-256) first.

## Read first
- `docs/CONTENT_PACKS.md` (E7.a), `data/rom-ranges.json`, `src/Game.Content/ClassicRomImage.cs`

## Steps
1. New console project `tools/Kunio.PackBuilder` (net8.0, references Game.Content), added to `Kunio.sln` (solution folder `tools`).
2. Writes the files and manifest exactly as the spec says (including content hashes).
3. `PackBuilderTests.cs`: builds a pack into a temp folder, loads it back (with the loader of E7.b if it exists, else a
   minimal reader in the test), builds the sparse ROM and runs 3 headless matches with equal hashes to the full ROM.

## Do not
- Never write the pack inside the repository except `artifacts/`.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: the whole solution passes with the same counts as before plus your new tests.

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E8.c: <summary>`.
