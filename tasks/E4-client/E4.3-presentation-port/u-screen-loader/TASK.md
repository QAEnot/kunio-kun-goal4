---
id: E4.3.u
title: Screen loader driver (07:E828, E8BA, E941, EC8F..ECCB)
status: done
estimate: 60m
depends: E4.3.l
scope: src/Game.Presentation/Port/ClassicScreenLoaderPpu.cs; tests/Game.Presentation.Tests/Port/ScreenLoaderPpuTests.cs; tasks/E4-client/E4.3-presentation-port/u-screen-loader/
owner:
assignee: codex
needs: rom
---

# E4.3.u Screen loader driver (07:E828, E8BA, E941, EC8F..ECCB)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicScreenLoaderPpu.Run(ram, rom, bus, screen)` reproduces 07:E828 completely (PPU and RAM): CHR banks (EE7D/EE9A), `$A000` mirroring (E828/E941), `$2001` (ECCB), NMI enable/disable (EE65/EE71), sound request C2E4, and the decoder of E4.3.l.

## Context
Its RAM effects must equal `ClassicScreenLoad.Load` (Core) for every screen; assert that too.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicScreenLoaderPpu.cs`
- `tests/Game.Presentation.Tests/Port/ScreenLoaderPpuTests.cs`

## Read first
- `python research/tools/asm.py list 07 E828 --max 120` and the subroutines listed in the title
- `src/Game.Core/ClassicScreenLoad.cs`; `ClassicNameTableDecoder.cs` (E4.3.l, read only)

## Steps
1. `ClassicScreenLoaderPpu.cs`: `public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, byte screen)`.
2. Test `MatchesRomForEveryScreen`: entry `0xE828` with A = screen, banks `12, 13`, every screen index in the table at
   `07:EA18` (find the count in the listing) × 20 random RAM states; also compare the RAM with `ClassicScreenLoad.Load`.

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~ScreenLoaderPpuTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.u: <summary>`.
