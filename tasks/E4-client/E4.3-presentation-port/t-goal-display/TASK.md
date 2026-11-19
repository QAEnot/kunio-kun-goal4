---
id: E4.3.t
title: Goal display of frame 0 (07:F166)
status: todo
estimate: 60m
depends: 
scope: src/Game.Presentation/Port/ClassicGoalDisplay.cs; tests/Game.Presentation.Tests/Port/GoalDisplayTests.cs; tasks/E4-client/E4.3-presentation-port/t-goal-display/
owner:
assignee: claude
needs: rom
---

# E4.3.t Goal display of frame 0 (07:F166)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` (mandatory conventions and the test recipe) and
`research/notes/PRESENTATION.md`.

## Goal
`ClassicGoalDisplay.Run` reproduces 07:F166 to its end exactly (PPU writes and RAM). F0B4 jumps here when the goal flag `$05F5` is not `$FF`.

## Context
See E4.3.d's card for the F0B4 decision. F166 branches on `$05F5` (`& $7F` < 2, sign) to F17A, F2AC or F2EA: read the whole routine first and note every RAM byte it reads.

Files you create (and only these, plus `NOTES.md` in this folder):
- `src/Game.Presentation/Port/ClassicGoalDisplay.cs`
- `tests/Game.Presentation.Tests/Port/GoalDisplayTests.cs`

## Read first
- `python research/tools/asm.py list 07 F166 --max 220` (follow every `JMP` until the routine returns)

## Steps
1. `ClassicGoalDisplay.cs`: `public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)` (drop `rom` if unused).
2. Test `GoalDisplayTests.MatchesRom`: entry `0xF166`, banks `12, 13`, ≥ 3000 cases, `$05F5` ≠ `$FF`, every branch covered.

## Do not
- Do not edit `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`, anything in `src/Game.Core/` or another
  leaf's files. Missing helpers go to `## Handoff` in `NOTES.md`.
- Do not skip RAM writes because they "look like scratch": every RAM byte is compared.
- Do not weaken the test (fewer cases, ignoring `UnknownRead`, comparing fewer bytes) to make it pass.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~GoalDisplayTests" --logger "console;verbosity=detailed"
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
- [ ] `status: done`, `owner:` empty, committed as `E4.3.t: <summary>`.
