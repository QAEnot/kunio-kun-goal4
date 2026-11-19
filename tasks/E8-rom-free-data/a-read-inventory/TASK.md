---
id: E8.a
title: Inventory of every ROM byte the game code reads
status: done
estimate: 60m
depends: 
scope: src/Game.Core/ClassicPrgRom.cs; src/Game.Core/AssemblyInfo.cs; tests/Game.Core.Tests/RomReadInventoryTests.cs; tests/Game.Core.Tests/RomReadCollector.cs; tests/Game.Presentation.Tests/Game.Presentation.Tests.csproj; research/tools/rom_inventory.py; research/notes/ROM_DATA.md; data/rom-ranges.json; tasks/E8-rom-free-data/a-read-inventory/
owner:
assignee: claude
needs: rom
---

# E8.a Inventory of every ROM byte the game code reads

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`research/notes/ROM_DATA.md` and `data/rom-ranges.json` list every PRG and CHR byte range that Core and Presentation read, found both statically (code) and dynamically (an observer hook during the whole test suite and long headless matches), with the class that reads each range.

## Context
`ClassicPrgRom` (`src/Game.Core/ClassicPrgRom.cs`) is the only access to ROM bytes: `ReadByte(ClassicRomAddress)`, `ReadWord`, `Slice`, `Bytes` (whole PRG span!), `ReadChr(bank, offset)`, `Chr`. `data/rom-ranges.json` contains **offsets only, no ROM bytes**, so it may be committed (check that it really contains no byte values).

## Read first
- `src/Game.Core/ClassicPrgRom.cs` (all members)
- `grep -rn "\.Bytes\b\|\.Chr\b\|ReadChr\|ReadByte\|ReadWord\|\.Slice(" src/` (every access site)
- `tests/Game.Core.Tests/HeadlessMatchRunTests.cs` (how to run long headless matches)

## Steps
1. In `ClassicPrgRom` add `internal static Action<int, int>? ReadObserver` (arguments: kind 0 = PRG offset, 1 = CHR offset;
   offset) and call it in every read path (`ReadByte`, `ReadWord` twice, `Slice` for each byte, `ReadChr`). For `Bytes` and
   `Chr` (whole spans) find every caller and either replace the call by `ReadByte`/`Slice` (only if the caller is in
   your scope — it is not: list them in `NOTES.md` as findings) or record the whole span as read. **Zero behaviour change**:
   the observer is null in production.
2. `RomReadInventoryTests.cs` (`[SkippableFact]`, ROM required) sets the observer to a collector and runs:
   (a) 30 headless matches with different seeds to the results screen (copy the loop of `HeadlessMatchRunTests`);
   (b) every half-time menu target and the results screen (reuse the setups in `tests/Game.Core.Tests/Screens/`);
   (c) the sound driver for every sound id `$01..$50` with 600 frame updates each (as `ClassicSoundDriverTests`);
   (d) the presentation ports that exist in `src/Game.Presentation/Port/` with one realistic RAM state each.
   It merges the collected offsets into ranges and writes `artifacts/rom-ranges.generated.json`.
3. Static check: for every access site found by the grep, find the table it reads (address and length from the listing:
   `python research/tools/asm.py list <bank> <addr> --data`) and make sure the generated ranges cover it. Add missing
   ranges by hand with a comment field `"source": "static: <Class>.<Method>"`.
4. Commit the final list as `data/rom-ranges.json`: `[{"kind":"prg","start":"0x1C000","length":256,"readers":["ClassicX"],"source":"dynamic"}, ...]`.
5. `research/notes/ROM_DATA.md`: table of ranges (source bank, CPU address, length, what it is, readers), totals
   (bytes of PRG/CHR used vs 128 KiB each), and the list of whole-span users (`Bytes`, `Chr`).

## Do not
- Do not commit ROM bytes (the JSON holds offsets and lengths only).
- Do not change behaviour of any read path.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: the whole solution passes with the same counts as before plus your new tests.

## Done when
- [x] Generated and static ranges merged; totals in `ROM_DATA.md`.
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E8.a: <summary>`.
