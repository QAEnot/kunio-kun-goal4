---
id: E3.3.e.1.b
title: Title screen sub-screens 0..3 and B (02:AA88, AAD9, AB78, ABDE, ABCE)
status: done
estimate: 60m
depends: E3.3.e.1.a
scope: src/Game.Core/Start/ClassicTitleSetup.cs; tests/Game.Core.Tests/Start/TitleSetupTests.cs; tests/Nes.Oracle/SubroutineRunner.cs; tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/b-title-setup/
owner:
assignee: claude
needs: rom
---

# E3.3.e.1.b Title screen sub-screens 0..3 and B (02:AA88, AAD9, AB78, ABDE, ABCE)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (the inventory this leaf comes from) and `research/notes/MATCH_START.md`.

## Goal
`ClassicTitleSetup` ports the routines below literally into Core (RAM effects, scratch included), so the start/menu path runs
natively instead of going to an unported host leaf.

## Context
Inventory E3.3.e.1 (coverage probes from power-on: default A+Start route and four random-input runs). Routines:
- `02:AA88 (sub 0), AAD9 (1), AB78 (2), ABDE (3), ABCE (B)`
- `02:AE49 (title memory clear, also clears $0300 through ($2C),Y), AE3D, AE01, B033 (helpers)`

Already ported helpers that these call: see the analysis output (mentioned = probably ported; check each). Test each sub-screen entry as a complete call with the far-call bank 02 mapped (r6 = 4, r7 = 5).

## Read first
- `tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/NOTES.md` (table row of this leaf, the analysis output)
- `python research/tools/asm.py list 02 <entry> --max 200` and `... reach 02 <entry>` for each routine
- `src/Game.Core/Screens/HalfTime/ClassicMenuScreen7.cs` and its tests (a ported menu screen: the model)
- the existing ports it must reuse (fixed-bank helpers, `ClassicStartDefaults`, `ClassicStartReset`, ...)

## Steps
1. `src/Game.Core/Start/ClassicTitleSetup.cs`: one public static entry per routine above, `(Span<byte> ram, ClassicPrgRom rom)`
   plus the registers the routine reads; original addresses as line comments; reuse existing Core ports for every
   call they already cover.
2. `tests/Game.Core.Tests/Start/TitleSetupTests.cs`: ROM differential test of each complete call (banks 4, 5), random RAM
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
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~TitleSetupTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
python scripts/tasks.py --check
```
Expected: all pass; the ROM tests ran (not skipped) and printed their call counts.

## Done when
- [x] Every routine above ported and differential-tested (call counts in `NOTES.md`), all branches covered.
- [x] `NOTES.md` written (files, confirmed findings with ROM addresses, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E3.3.e.1.b: …`.
