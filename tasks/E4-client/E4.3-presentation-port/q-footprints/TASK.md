---
id: E4.3.q
title: Menu footprints / far $04 (01:B0B9)
status: todo
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicFootprints.cs; tests/Game.Presentation.Tests/Port/FootprintsTests.cs; tasks/E4-client/E4.3-presentation-port/q-footprints/
owner:
assignee: claude
needs: rom
---

# E4.3.q Menu footprints / far $04 (01:B0B9)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicFootprints.Run` reproduces source bank 01 routine B0B9 (target of far call `$04`, used by 07:EFAD for `$59` ∈ {5, 8, $0A} with `$05E8` ≠ 0).

## Context
Far call `$04` goes through 07:C344 to 01:8000, which is `JMP B0B9`. Port only the target (B0B9 to its return); the far-call wrapper's own effects are applied by the caller (E4.3.p) with `ClassicCpuSpace.FarCallEffects`.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicFootprints.cs`
- `tests/Game.Presentation.Tests/Port/FootprintsTests.cs`

## Read first
- `python research/tools/asm.py reach 01 B0B9` (all reachable code, 159 instructions)
- `python research/tools/asm.py list 01 B0B9 --max 200`

## Steps
1. `ClassicFootprints.cs`: `public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)`. ROM tables of bank 01:
   `rom.ReadByte(ClassicRomAddress.Source(1, ...))`.
2. Test `FootprintsTests.MatchesRom`: entry `0xB0B9`, banks `2, 3` (source bank 01), ≥ 3000 cases, all branches.

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~FootprintsTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.q: <summary>`.
