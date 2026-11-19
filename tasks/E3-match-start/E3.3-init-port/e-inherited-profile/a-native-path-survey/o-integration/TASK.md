---
id: E3.3.e.1.o
title: Native title and menus in the main loop (screen 1 → far $18, screen 2 subs 0..3, 5, 6, C, E)
status: todo
estimate: 60m
depends: E3.3.e.1.b, E3.3.e.1.c, E3.3.e.1.d, E3.3.e.1.g, E3.3.e.1.i, E3.3.e.1.j, E3.3.e.1.k, E3.3.e.1.m, E3.3.e.1.n
scope: src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicHalfTimeMenu.cs; src/Game.Core/Start/ClassicStartScreens.cs; tests/Game.Core.Tests/Start/StartScreensTests.cs; tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/o-integration/
owner:
assignee: claude
needs: rom
---

# E3.3.e.1.o Native title and menus in the main loop (screen 1 → far $18, screen 2 subs 0..3, 5, 6, C, E)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (the inventory this leaf comes from) and `research/notes/MATCH_START.md`.

## Goal
`ClassicStartScreens` ports the routines below literally into Core (RAM effects, scratch included), so the start/menu path runs
natively instead of going to an unported host leaf.

## Context
Inventory E3.3.e.1 (coverage probes from power-on: default A+Start route and four random-input runs). Routines:
- ClassicMatchStep screen 1 (07:C25D → far $18 → 02:AA6B dispatcher, table 02:AA70)
- 05:8055 dispatcher: subs 0 (8083), C (shares A778 with D), and the new handlers

This leaf edits the shared files `src/Game.Core/ClassicMatchStep.cs` and `src/Game.Core/ClassicHalfTimeMenu.cs` (Handles). Acceptance: from the power-on port, the default A+Start input reaches 07:C478 with $58 = 0, $59 = 0 at the same step count and RAM as the probe `cov-default` (frame 851) — compare against a Mesen reference capture of the same run.

## Read first
- `tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (table row of this leaf, the analysis output)
- `python research/tools/asm.py list 07 <entry> --max 200` and `... reach 07 <entry>` for each routine
- `src/Game.Core/Screens/HalfTime/ClassicMenuScreen7.cs` and its tests (a ported menu screen: the model)
- the existing ports it must reuse (fixed-bank helpers, `ClassicStartDefaults`, `ClassicStartReset`, ...)

## Steps
1. `src/Game.Core/Start/ClassicStartScreens.cs`: one public static entry per routine above, `(Span<byte> ram, ClassicPrgRom rom)`
   plus the registers the routine reads; original addresses as line comments; reuse existing Core ports for every
   call they already cover.
2. `tests/Game.Core.Tests/Start/StartScreensTests.cs`: ROM differential test of each complete call (banks 12, 13), random RAM
   constrained only to values the game uses (document each constraint), at least 2000 calls per entry, every branch
   hit (assert the path set), all non-stack RAM compared, no unknown reads.
3. Inputs that hang or reach unmodelled memory throw `NotSupportedException` and have their own test.

## Do not
- Do not edit files outside `scope:`; report needed changes of shared files under `## Handoff`.
- Do not invent values (power-on RAM, seeds, menu defaults): take them from the ROM or as inputs.
- Do not weaken a test to make it pass.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~StartScreensTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
python scripts/tasks.py --check
```
Expected: all pass; the ROM tests ran (not skipped) and printed their call counts.

## Done when
- [ ] Every routine above ported and differential-tested (call counts in `NOTES.md`), all branches covered.
- [ ] `NOTES.md` written (files, confirmed findings with ROM addresses, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E3.3.e.1.o: …`.
