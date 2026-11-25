---
id: E3.3.e.1.d
title: Title sub-screen A (02:ACBD): transition into the menus
status: done
estimate: 60m
depends: E3.3.e.1.c
scope: src/Game.Core/Start/ClassicTitleMenuEntry.cs; tests/Game.Core.Tests/Start/TitleMenuEntryTests.cs; src/Game.Core/Start/ClassicTitleSetup.cs; tests/Game.Core.Tests/Start/TitleSetupTests.cs; tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/p-title-demo-kick/; tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/d-title-menu-entry/
owner:
assignee: claude
needs: rom
---

# E3.3.e.1.d Title sub-screen A (02:ACBD): transition into the menus

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (the inventory this leaf comes from) and `research/notes/MATCH_START.md`.

## Goal
`ClassicTitleMenuEntry` ports the routines below literally into Core (RAM effects, scratch included), so the start/menu path runs
natively instead of going to an unported host leaf.

## Context
Inventory E3.3.e.1 (coverage probes from power-on: default A+Start route and four random-input runs). Routines:
- `02:ACBD (subs 7 and A)`
- `02:ACF8 (246 instructions reachable), AE9B, AA20, AA2F (helpers)`

267 new instructions: if ACF8 alone exceeds the hour, split it out as its own leaf first (card format) and make this one depend on it.

## Read first
- `tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (table row of this leaf, the analysis output)
- `python research/tools/asm.py list 02 <entry> --max 200` and `... reach 02 <entry>` for each routine
- `src/Game.Core/Screens/HalfTime/ClassicMenuScreen7.cs` and its tests (a ported menu screen: the model)
- the existing ports it must reuse (fixed-bank helpers, `ClassicStartDefaults`, `ClassicStartReset`, ...)

## Steps
1. `src/Game.Core/Start/ClassicTitleMenuEntry.cs`: one public static entry per routine above, `(Span<byte> ram, ClassicPrgRom rom)`
   plus the registers the routine reads; original addresses as line comments; reuse existing Core ports for every
   call they already cover.
2. `tests/Game.Core.Tests/Start/TitleMenuEntryTests.cs`: ROM differential test of each complete call (banks 4, 5), random RAM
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
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~TitleMenuEntryTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
python scripts/tasks.py --check
```
Expected: all pass; the ROM tests ran (not skipped) and printed their call counts.

## Done when
- [x] Every routine above ported and differential-tested (call counts in `NOTES.md`), all branches covered.
- [x] `NOTES.md` written (files, confirmed findings with ROM addresses, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E3.3.e.1.d: …`.
