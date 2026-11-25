---
id: E3.3.e.1.p
title: Title sub-screen 7 after the attract demo (02:ACF8 → AEF7 kick scripts)
status: deferred
estimate: 60m
depends: E3.3.e.1.d, E3.3.e.1.e
scope: src/Game.Core/Start/ClassicTitleMenuEntry.cs; tests/Game.Core.Tests/Start/TitleMenuEntryTests.cs; tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/p-title-demo-kick/
owner:
assignee: claude
needs: rom
---

# E3.3.e.1.p Title sub-screen 7 after the attract demo (02:ACF8 → AEF7 kick scripts)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/d-title-menu-entry/NOTES.md`.

## Goal
`ClassicTitleMenuEntry.Run` also handles sub-screen 7: 02:ACF8 with `$59 < 8` masks the pads and jumps to 02:AEF7,
which picks one of the demo's kick scripts by `$9E` (table 02:AEFC: AF04, AF04, AF96?, AFF4 — verify) and steps it
by `$95` (table 02:AF09, seven entries for the first script).

## Context
Split out of E3.3.e.1.d (the card allowed it: ACF8 was larger than one leaf). Sub-screen 7 is reached only after
the attract demo (sub 4, E3.3.e.1.e, deferred): sub 5 picks `$9E` = RNG & 3, sub 6 plays the kick, sub 7 runs the
script. Without the demo the title never reaches it, hence deferred with E3.3.e.1.e. Today sub 7 throws
`NotSupportedException` in `ClassicTitleMenuEntry.Run`.

## Read first
- `src/Game.Core/Start/ClassicTitleMenuEntry.cs` (sub A: ACF8's other branch, the model) and its test.
- ROM: 02:AEF7 onward (the listing mis-decodes the word tables after `JSR C053`; read them with
  `python research/tools/asm.py bytes 02 AEFC 8`).

## Steps
1. Port AEF7 and its script states into `ClassicTitleMenuEntry` (sub 7 branch of ACF8: `$08 &= $30`, then AEF7).
2. Extend `TitleMenuEntryTests` with sub 7: states from Core's sub 5 (all four `$9E`) and sub 6 frames, ≥ 2000 ROM
   calls, every script state covered.

## Do not
- Do not edit files outside `scope:`.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~TitleMenuEntryTests" --logger "console;verbosity=detailed"
python scripts/tasks.py --check
```

## Done when
- [ ] Sub 7 ported and differential-tested (call counts in `NOTES.md`), all script states covered.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E3.3.e.1.p: …`.
