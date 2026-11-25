---
id: E3.3.e.1.a
title: Power-on and runtime setup (07:FD8F..FE0D, C3D4..C477)
status: done
estimate: 60m
depends: 
scope: src/Game.Core/Start/ClassicPowerOn.cs; tests/Game.Core.Tests/Start/PowerOnTests.cs; tests/Nes.Oracle/SubroutineRunner.cs; tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/a-power-on/
owner:
assignee: claude
needs: rom
---

# E3.3.e.1.a Power-on and runtime setup (07:FD8F..FE0D, C3D4..C477)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (the inventory this leaf comes from) and `research/notes/MATCH_START.md`.

## Goal
`ClassicPowerOn` ports the routines below literally into Core (RAM effects, scratch included), so the start/menu path runs
natively instead of going to an unported host leaf.

## Context
Inventory E3.3.e.1 (coverage probes from power-on: default A+Start route and four random-input runs). Routines:
- `07:FD8F (reset to the C3D4 jump; RNG seed from power-on RAM, FDED..FE0B)`
- `07:C3D4..C477 (runtime setup up to the first C478)`
- `07:EF64, EF54, EF0A (via C077 too), ED39, D036, EE71, ECEB, EF14, EF27, EF3E (helpers)`

Power-on RAM is an input (the Mesen AllZeros setting gives seed $2525, E3.3.e); the port takes the 2 KiB power-on image as a parameter and never invents it. PPU/APU writes are presentation: record them only where a later RAM effect depends on them. Test: entry FD8F with `runner.StopAt = 0xC478` on random power-on images (stack page too: FDED reads $0100,Y).

## Read first
- `tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (table row of this leaf, the analysis output)
- `python research/tools/asm.py list 07 <entry> --max 200` and `... reach 07 <entry>` for each routine
- `src/Game.Core/Screens/HalfTime/ClassicMenuScreen7.cs` and its tests (a ported menu screen: the model)
- the existing ports it must reuse (fixed-bank helpers, `ClassicStartDefaults`, `ClassicStartReset`, ...)

## Steps
1. `src/Game.Core/Start/ClassicPowerOn.cs`: one public static entry per routine above, `(Span<byte> ram, ClassicPrgRom rom)`
   plus the registers the routine reads; original addresses as line comments; reuse existing Core ports for every
   call they already cover.
2. `tests/Game.Core.Tests/Start/PowerOnTests.cs`: ROM differential test of each complete call (banks 12, 13), random RAM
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
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~PowerOnTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
python scripts/tasks.py --check
```
Expected: all pass; the ROM tests ran (not skipped) and printed their call counts.

## Done when
- [x] Every routine above ported and differential-tested (call counts in `NOTES.md`), all branches covered.
- [x] `NOTES.md` written (files, confirmed findings with ROM addresses, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E3.3.e.1.a: …`.
