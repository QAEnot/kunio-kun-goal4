---
id: E3.3.f
title: Build the first-kickoff-entry state from verified startup components
status: todo
estimate: 60m
depends: E3.2, E3.3.a, E3.3.c, E3.3.d, E3.3.e, E3.3.e.1, E3.3.e.2, E3.3.g, E3.4
scope: src/Game.Core/Start/ClassicStartBuilder.cs; src/Game.Core/ClassicMatch.cs; tests/Game.Core.Tests/Start/; tasks/E3-match-start/E3.3-init-port/f-state-builder/
owner: 
assignee: claude
needs: rom
---

# E3.3.f Build the first-kickoff-entry state from verified startup components

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`research/notes/MATCH_START.md`, `research/notes/MATCH_OPTIONS.md`, `tasks/E3-match-start/GROUP.md` and the
`NOTES.md` of every finished E3 leaf you depend on. Addresses are source banks (`05:929B` = bank 05).

## Goal
`ClassicMatch.NewMatch(rom, options)` returns the exact RAM the ROM has at the first `$58 = 0, $59 = 0` step (before kickoff setup) for every supported option set, built only from ported routines and the verified profile.

## Context
Components: options model E3.2 (`ClassicMatchOptions`), defaults E3.3.a, environment E3.3.b, reset E3.3.c, final transition E3.3.d, inherited profile E3.3.e, menu tail E3.3.g. Keep the distinction between options-selected and random environment; give the RNG seed explicit semantics. Supported profiles/modes are only those whose ordering and inherited state have evidence; reject others with `NotSupportedException` naming the missing evidence.

## Read first
- `src/Game.Core/ClassicMatch.cs` (`NewMatch` currently throws), `src/Game.Core/ClassicMatchOptions.cs`
- `src/Game.Core/Start/*.cs` and the NOTES of E3.3.a..g
- `tests/Game.Core.Tests/Start/StartCaptureTests.cs` (E3.4 references)

## Steps
1. `src/Game.Core/Start/ClassicStartBuilder.cs`: composes the components in the ROM's order and returns the 2048-byte state.
2. `ClassicMatch.NewMatch` calls it for supported options and throws for the others.
3. Make E3.4's `NewMatchMatchesCapturedStarts` pass (it currently skips because `NewMatch` throws): byte-by-byte equality
   with the menu-only snapshots, with the justified interrupt mask (`MesenMatchStepTests.IsInterruptDomain`).
4. If E3.3.e exposes unresolved profile leaves, add them to `depends:` first; never replace missing data with zeros.

## Do not
- No captured RAM as production input, no hard-coded private snapshot bytes.
- Do not run `ClassicKickoffSetup` inside `NewMatch`: the target is the step **before** kickoff setup.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~Start" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
python scripts/tasks.py --check
git diff --check
```

## Done when
- [ ] `NewMatchMatchesCapturedStarts` passes for every captured option set (numbers in `NOTES.md`).
- [ ] `NOTES.md`: evidence (ROM addresses, capture names), changed files, supported and unsupported paths, test
      commands with results (numbers), follow-ups.
- [ ] Private ROM, snapshots and traces stay git-ignored; nothing from them is committed.
- [ ] `status: done`, `owner:` empty, committed as `E3.3.f: <summary>` after the checks pass.
