---
id: E4.3.d
title: Field tile columns of frame 0 (07:F0CE..F160)
status: todo
estimate: 45m
depends: 
scope: src/Game.Presentation/Port/ClassicFieldColumns.cs; tests/Game.Presentation.Tests/Port/FieldColumnsTests.cs; tasks/E4-client/E4.3-presentation-port/d-field-columns/
owner:
assignee: claude
needs: rom
---

# E4.3.d Field tile columns of frame 0 (07:F0CE..F160)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicFieldColumns.Run` reproduces 07:F0CE..F160 exactly: the upload of the two field tile columns (`$0142..` to `$20xx`, `$015C..` to `$28xx`) and the attribute bytes (`$058F/$059A`, `$0596/$05A1`), with the `$05AB` flag updates.

## Context
Frame 0 of a match step (`$51 = 0`) runs 07:F0B4: `$05AB` bit 7 set → F0CE (this leaf, the scrolling field columns); else goal flag `$05F5` ≠ `$FF` → F166 (E4.3.t); else `$05F8` negative → E170 (E4.3.w). E4.3.w ports the dispatcher and calls your class. The column bytes are read from `$0142..$015B` and `$015C..$016B`: that is the stack page, used as data by this game; `PortTestKit.AssertRam` compares `$0100..$01BF`.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicFieldColumns.cs`
- `tests/Game.Presentation.Tests/Port/FieldColumnsTests.cs`

## Read first
- `python research/tools/asm.py list 07 F0B4 --max 120` (F0B4 to the `RTS` after F15D; ignore F166 and later)

## Steps
1. `ClassicFieldColumns.cs`: `public static void Run(Span<byte> ram, PpuBus bus)` = F0CE..F160 (to its `RTS`).
2. Test `FieldColumnsTests.MatchesRom`: entry `0xF0CE`, banks `12, 13`, ≥ 3000 cases with `$05AB` bit 6 set and clear;
   assert both paths (with and without the attribute loops F121..F15C) are taken.

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~FieldColumnsTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.d: <summary>`.
