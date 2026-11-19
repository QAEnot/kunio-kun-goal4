---
id: E3.3.e.1.g
title: Menu sub-screen 1 handler (05:8338, $59 = 1 / $81)
status: todo
estimate: 60m
depends: E3.3.e.1.f
scope: src/Game.Core/Start/ClassicMenuScreen1.cs; tests/Game.Core.Tests/Start/MenuScreen1Tests.cs; tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/g-menu1/
owner:
assignee: claude
needs: rom
---

# E3.3.e.1.g Menu sub-screen 1 handler (05:8338, $59 = 1 / $81)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (the inventory this leaf comes from) and `research/notes/MATCH_START.md`.

## Goal
`ClassicMenuScreen1` ports the routines below literally into Core (RAM effects, scratch included), so the start/menu path runs
natively instead of going to an unported host leaf.

## Context
Inventory E3.3.e.1 (coverage probes from power-on: default A+Start route and four random-input runs). Routines:
- `05:8338 (first entry $59 = 1 and the running state $81)`

Follow ClassicMenuScreen7/8 (ported by E1.7) for structure.

## Read first
- `tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (table row of this leaf, the analysis output)
- `python research/tools/asm.py list 05 <entry> --max 200` and `... reach 05 <entry>` for each routine
- `src/Game.Core/Screens/HalfTime/ClassicMenuScreen7.cs` and its tests (a ported menu screen: the model)
- the existing ports it must reuse (fixed-bank helpers, `ClassicStartDefaults`, `ClassicStartReset`, ...)

## Steps
1. `src/Game.Core/Start/ClassicMenuScreen1.cs`: one public static entry per routine above, `(Span<byte> ram, ClassicPrgRom rom)`
   plus the registers the routine reads; original addresses as line comments; reuse existing Core ports for every
   call they already cover.
2. `tests/Game.Core.Tests/Start/MenuScreen1Tests.cs`: ROM differential test of each complete call (banks 10, 11), random RAM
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
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~MenuScreen1Tests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
python scripts/tasks.py --check
```
Expected: all pass; the ROM tests ran (not skipped) and printed their call counts.

## Done when
- [ ] Every routine above ported and differential-tested (call counts in `NOTES.md`), all branches covered.
- [ ] `NOTES.md` written (files, confirmed findings with ROM addresses, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E3.3.e.1.g: …`.
