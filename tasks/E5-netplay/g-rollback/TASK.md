---
id: E5.g
title: Client rollback core (prediction, rollback window, re-simulation)
status: done
estimate: 60m
depends: E5.c
scope: src/Game.Net/Client/Rollback/; src/Game.Net/Simulation/; tests/Game.Net.Tests/Client/Rollback/; docs/NETPLAY.md; tasks/E5-netplay/g-rollback/
owner:
assignee: claude
needs: rom
---

# E5.g Client rollback core (prediction, rollback window, re-simulation)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2 (developer, 2026-12-08: take epic E5 now).

## Goal
`RollbackSession` implements NETPLAY.md §7 for one client: own input with delay d, prediction of other slots, rollback on corrected inputs within W = 4 steps, confirmed snapshot, hold when the window is full.

## Context
Engine-free; the Godot client (E5.m) drives it once per local step and renders `PresentRam`.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §6 (rollback window), §7; `src/Game.Core/ClassicMatch.cs` (`SaveState`, `LoadState`, `Hash`)

## Steps
1. `RollbackSession.cs`: `RollbackSession(ClassicPrgRom rom, byte[] start, int ownSlot, int delay)`; `AddLocalInput(byte pad)`; `OnConfirmed(int step, ReadOnlySpan<byte> slots12)`; `bool TryAdvance()` (false when holding); `ReadOnlySpan<byte> PresentRam`; counters `Rollbacks`, `ResimulatedSteps`.
2. Ring of W + 1 snapshots; prediction = last known byte of the slot. A snapshot is `ClassicMatch.SaveState()` (`SnapshotSize` = 0x801: RAM + the pad 3 freeze flag, E4.10), not the RAM alone.
3. Tests (pure, no transport): `NoMispredictionNoRollback`, `CorrectionRollsBackAndMatchesTruth` (random inputs, confirmations late by 0..4 steps → after the last confirmation the present state equals an offline run with the true inputs, 2000 steps, ROM-skippable), `HoldsWhenWindowFull`.

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).
- Do not touch timing/clock code (E5.h).

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Rollback"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all rollback tests pass.

## Done when
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E5.g: <summary>`.
