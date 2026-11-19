---
id: E4.3.l
title: Screen loader: compressed name tables (07:E8E6, E9D2, E9F9)
status: done
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicNameTableDecoder.cs; tests/Game.Presentation.Tests/Port/NameTableDecoderTests.cs; tasks/E4-client/E4.3-presentation-port/l-name-table-decoder/
owner:
assignee: codex
needs: rom
---

# E4.3.l Screen loader: compressed name tables (07:E8E6, E9D2, E9F9)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicNameTableDecoder` reproduces the decompressor 07:E8E6 and its PPU writers 07:E9D2/E9F9: it reads compressed name-table data from CHR ROM through the PPU (`$2007` reads) and writes the result with `$2006/$2007`.

## Context
`src/Game.Core/ClassicScreenLoad.cs` ports only the RAM effects of the loader 07:E828. The reads go through the PPU's read buffer: `PpuBus.Read(0x2007)` models it (CHR via the MMC3 banks in `PpuState`). E4.3.u ports the loader that calls you.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicNameTableDecoder.cs`
- `tests/Game.Presentation.Tests/Port/NameTableDecoderTests.cs`

## Read first
- `python research/tools/asm.py list 07 E8E6 --max 80`, `... list 07 E9D2`, `... list 07 E9F9`
- `src/Game.Core/ClassicScreenLoad.cs` (what Core already reproduces)
- `tests/Nes.Oracle/MiniPpu.cs` (how the oracle models these reads)

## Steps
1. `ClassicNameTableDecoder.cs`: one `public static void` method per ROM entry (`E8E6`, `E9D2`, `E9F9`) with the
   registers the ROM passes as parameters (read how E828 calls them).
2. Tests: entries `0xE8E6` (with the CHR banks and PPU address set as E828 sets them before the call; set up the oracle by
   writing them first through a small ROM-free preamble: simplest is to call `runner.Call(0xE828, ...)` with `StopAt` at the
   `JSR E8E6` and then continue РІР‚вЂќ or construct the state by hand and document it), РІвЂ°Тђ 200 cases over all screens the loader
   table at `07:EA18` lists.

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~NameTableDecoderTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.l: <summary>`.
