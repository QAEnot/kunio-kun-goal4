---
id: E8.b
title: ClassicPrgRom built from byte ranges (no full ROM needed)
status: done
estimate: 60m
depends: E8.a
scope: src/Game.Core/ClassicPrgRom.cs; src/Game.Core/ClassicDataMissingException.cs; tests/Game.Core.Tests/SparseRomTests.cs; tests/Game.Core.Tests/RomReadInventoryTests.cs; research/tools/rom_inventory.py; data/rom-ranges.json; research/notes/ROM_DATA.md; tasks/E8-rom-free-data/b-sparse-rom/
owner:
assignee: claude
needs: rom
---

# E8.b ClassicPrgRom built from byte ranges (no full ROM needed)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`ClassicPrgRom.FromRanges(IEnumerable<(int Kind, int Start, byte[] Bytes)>)` builds a ROM object that holds only the given PRG/CHR ranges; reading anything else throws `ClassicDataMissingException` with the offset. Headless matches on the sparse ROM built from `data/rom-ranges.json` give the same RAM hashes as on the full ROM.

## Context
E8.a produced `data/rom-ranges.json` and the list of whole-span users. Whole-span accessors (`Bytes`, `Chr`) must keep working: return a span over a full-size buffer where missing bytes are… not allowed to be read — so for them throw `NotSupportedException` in sparse mode unless E8.a removed every whole-span user (then delete or keep them as full-ROM-only and document).

## Read first
- `src/Game.Core/ClassicPrgRom.cs`, `data/rom-ranges.json`, `research/notes/ROM_DATA.md`

## Steps
1. Store a presence bitmap (one bit per PRG and CHR byte) next to the data; the full-ROM constructors set all bits.
2. `FromRanges(...)`: validates offsets (inside 128 KiB each, no overlap conflicts), copies bytes, sets bits.
3. Every read checks the bit (cheap: a `ulong[]` bitmap) and throws `ClassicDataMissingException(kind, offset)`.
4. `SparseRomTests.cs`: build the sparse ROM from the real ROM using `data/rom-ranges.json`; run 10 headless matches
   (seeds as `HeadlessMatchRunTests`) on both and compare `ClassicMatch.Hash` after every 100 steps; and a test that a
   missing offset throws with the right message.
5. Measure the cost: run `HeadlessFullMatchPerformanceTests` before and after; the slowdown must be < 5 % (write numbers).

## Do not
- Do not change any reader class; only `ClassicPrgRom` and the new exception.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: the whole solution passes with the same counts as before plus your new tests.

## Done when
- [x] Hashes equal for 10 matches; performance numbers in `NOTES.md`.
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E8.b: <summary>`.
