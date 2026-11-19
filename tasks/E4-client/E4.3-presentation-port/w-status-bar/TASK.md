---
id: E4.3.w
title: Status bar and frame-0 dispatch (07:E170, F0B4..F0CD)
status: todo
estimate: 60m
depends: E4.3.d, E4.3.t
scope: src/Game.Presentation/Port/ClassicStatusBar.cs; tests/Game.Presentation.Tests/Port/StatusBarTests.cs; tasks/E4-client/E4.3-presentation-port/w-status-bar/
owner:
assignee: claude
needs: rom
---

# E4.3.w Status bar and frame-0 dispatch (07:E170, F0B4..F0CD)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicStatusBar` reproduces 07:E170 (status bar) and the frame-0 dispatcher 07:F0B4..F0CD, which calls `ClassicFieldColumns.Run` (E4.3.d), `ClassicGoalDisplay.Run` (E4.3.t) or the status bar.

## Context
F0B4: `$05AB` bit 7 set → F0CE; else `$05F5` ≠ `$FF` → F166; else `$05F8` negative → E170; else `RTS`.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicStatusBar.cs`
- `tests/Game.Presentation.Tests/Port/StatusBarTests.cs`

## Read first
- `python research/tools/asm.py list 07 F0B4 --max 12` and `... list 07 E170 --max 120`
- `ClassicFieldColumns.cs` (E4.3.d) and `ClassicGoalDisplay.cs` (E4.3.t), read only

## Steps
1. `ClassicStatusBar.cs`: `public static void Frame0(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)` = F0B4..F0CD and
   `public static void StatusBar(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)` = E170.
2. Tests: `StatusBarMatchesRom` (entry `0xE170`) and `Frame0MatchesRom` (entry `0xF0B4`), banks `12, 13`, ≥ 2000 cases each,
   all four F0B4 outcomes covered.

## Do not
- Do not change the classes of E4.3.d/E4.3.t; report problems under `## Handoff`.
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~StatusBarTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.w: <summary>`.
