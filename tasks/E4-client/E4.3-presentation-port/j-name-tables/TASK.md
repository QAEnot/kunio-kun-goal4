---
id: E4.3.j
title: Field name tables after a screen change (07:E3D9, E481..E5A1)
status: done
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicFieldNameTables.cs; tests/Game.Presentation.Tests/Port/FieldNameTablesTests.cs; tasks/E4-client/E4.3-presentation-port/j-name-tables/
owner:
assignee: codex
needs: rom
---

# E4.3.j Field name tables after a screen change (07:E3D9, E481..E5A1)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicFieldNameTables.Run` reproduces 07:E3D9 and its subroutines (E15B, E481, E4AF, E52A, E538, E5A1, EED3): direct `$2006/$2007` writes with rendering off, `$4C` bit 2, scratch `$1C..$20/$2C/$2D`.

## Context
Skipped by the headless host today; called after a screen change.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicFieldNameTables.cs`
- `tests/Game.Presentation.Tests/Port/FieldNameTablesTests.cs`

## Read first
- `python research/tools/asm.py list 07 E3D9 --max 120` and each subroutine (`list 07 E481`, `E4AF`, `E52A`, `E538`, `E5A1`)

## Steps
1. `ClassicFieldNameTables.cs`: `public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)`, subroutines as
   private methods named by address.
2. Test `FieldNameTablesTests.MatchesRom`: entry `0xE3D9`, banks `12, 13`, РІвЂ°Тђ 2000 cases (it writes thousands of bytes
   per call: if a call takes > 1 s, 300 cases are enough; note the number).

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~FieldNameTablesTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.j: <summary>`.
