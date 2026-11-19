---
id: E4.3.k
title: Field setup name-table text (far $03 РІвЂ вЂ™ 03:A995)
status: done
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicSetupText.cs; tests/Game.Presentation.Tests/Port/SetupTextTests.cs; tasks/E4-client/E4.3-presentation-port/k-setup-text/
owner:
assignee: codex
needs: rom
---

# E4.3.k Field setup name-table text (far $03 РІвЂ вЂ™ 03:A995)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicSetupText.Run` reproduces 03:A995 (target of far call `$03`; 199 reachable instructions), which puts the field setup text into the upload queues.

## Context
Called inside the logic step; the headless host skips it today (`ClassicHeadlessHost.IsPresentation`). E4.3.n calls your port at that point.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicSetupText.cs`
- `tests/Game.Presentation.Tests/Port/SetupTextTests.cs`

## Read first
- `python research/tools/asm.py reach 03 A995` and `... list 03 A995 --max 250` (JSR A9A9, AADC, AB01 are inside bank 03)

## Steps
1. `ClassicSetupText.cs`: `public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)`; the internal
   subroutines become private methods named by address (`A9A9`, `Aadc`, `Ab01`). Bank 03 tables:
   `ClassicRomAddress.Source(3, ...)`.
2. Test `SetupTextTests.MatchesRom`: entry `0xA995`, banks `6, 7` (source bank 03), РІвЂ°Тђ 3000 cases, all branches.

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~SetupTextTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.k: <summary>`.
