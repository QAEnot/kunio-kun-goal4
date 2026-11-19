---
id: E4.3.g
title: Objects to OAM (far $01 РІвЂ вЂ™ 04:8031)
status: done
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicSpriteOam.cs; tests/Game.Presentation.Tests/Port/SpriteOamTests.cs; tasks/E4-client/E4.3-presentation-port/g-sprites-oam/
owner:
assignee: codex
needs: rom
---

# E4.3.g Objects to OAM (far $01 РІвЂ вЂ™ 04:8031)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicSpriteOam.Run` reproduces 04:8031 (target of far call `$01`, 323 reachable instructions, no subroutine calls): it builds the OAM buffer `$0200..$02FF` from the sprite priority list and the animation data.

## Context
The headless host applies only `$F4 := 0` from this routine (`ClassicHeadlessHost`). The whole OAM content is what the picture needs. If the port does not fit in 60 minutes, follow tasks/README.md rule 8 (stop at a consistent point, mark `blocked`, create child leaves).

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicSpriteOam.cs`
- `tests/Game.Presentation.Tests/Port/SpriteOamTests.cs`

## Read first
- `python research/tools/asm.py reach 04 8031` and `... list 04 8031 --max 400`
- `src/Game.Core/ClassicHeadlessHost.cs` (what is known about this routine)
- `src/Game.Core/ClassicSpriteOrder.cs` (the list 07:EB8C builds: `$F4` count and the list bytes)

## Steps
1. `ClassicSpriteOam.cs`: `public static void Run(Span<byte> ram, ClassicPrgRom rom)` (no PPU writes: it only writes RAM;
   if the listing shows PPU writes, add `PpuBus bus`). Bank 04 tables: `ClassicRomAddress.Source(4, ...)`.
2. Test `SpriteOamTests.MatchesRom`: entry `0x8031`, banks `8, 9` (source bank 04), РІвЂ°Тђ 3000 cases. Build realistic inputs:
   a sprite list of 0..20 entries with valid object indices (read `ClassicSpriteOrder` for the format), object animation
   bytes in the ranges the tables allow (find the table sizes in the listing), `$5C` bit 7 set and clear (paused early return).
3. Also run it on the RAM of real match states: for each `research/traces/*.csv.start.txt` (load with `CaptureStart.Load`,
   skip when absent) call ROM and port and compare.

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~SpriteOamTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release
python scripts/tasks.py --check
```
Expected: all tests pass, the ROM tests ran (not skipped) and printed their call counts.

## Done when
- [ ] The ROM test ran (not skipped) and printed its call count; the count is in `NOTES.md`.
- [ ] Every branch of the routine is covered by the test (the path set is asserted).
- [ ] Hanging/unsupported inputs throw `NotSupportedException` and have their own test.
- [ ] The whole `tests/Game.Presentation.Tests` project passes; `python scripts/tasks.py --check` shows no new warning.
- [ ] `NOTES.md` lists files, confirmed findings (with ROM addresses), hypotheses, test results, handoff.
- [ ] `status: done`, `owner:` empty, committed as `E4.3.g: <summary>`.
