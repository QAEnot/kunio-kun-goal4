---
id: E6.b
title: `HumanControl` state, snapshot and hash
status: done
estimate: 60m
depends: E6.a
scope: src/Game.Core/Flow/HumanControl.cs; src/Game.Core/ClassicMatch.cs; src/Game.Core/ClassicPadPoll.cs; tests/Game.Core.Tests/Flow/HumanControlTests.cs; tasks/E6-twelve-players/b-human-control/
owner:
assignee: claude
needs: rom
---

# E6.b `HumanControl` state, snapshot and hash

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `research/notes/TWELVE_PLAYERS.md`.

## Goal
A `HumanControl` class holds, per human number 1-12, the driven object ($FF = none) and the pad record (hold, press, 7 gesture bytes, T358 press counter); `ClassicStepState` carries it, and the match snapshot and hash include it while it is active. Classic snapshots and hashes are unchanged.

## Context
Design §3.1. The RAM has room for four pads only; the extra humans' records live outside it, like `T358Passes` (E17.c). E6.c routes input through it, E6.d fills it from `MatchConfig`.

## Read first
- `research/notes/TWELVE_PLAYERS.md` (the design, sections named below).
- `src/Game.Core/Flow/T358Passes.cs` (`Save`/`Load`/`Active`: the pattern to copy).
- `src/Game.Core/ClassicMatch.cs` (`SaveState`, `SnapshotSize`, `Hash`), `ClassicPadPoll.cs` (`ClassicStepState`).

## Steps
1. `public sealed class HumanControl` in `Kunio.Game.Core.Flow`: `const int Humans = 12, RecordSize = 10, Size = Humans * RecordSize`; `byte Object(int human)`, `void SetObject(int human, byte obj)`, `Span<byte> Record(int human)` (hold, press, `$056C,$0570,$0574,$0578,$057C,$0580,$0584` order, press counter); `bool Active`; `Save(Span<byte>)`, `Load(ReadOnlySpan<byte>)` rejecting bytes it cannot produce (object > $0B and not $FF).
2. `ClassicStepState.Humans` (nullable: null = classic). `ClassicMatch.SnapshotSize` unchanged for classic; an extended snapshot is `SnapshotSize + HumanControl.Size` (the constructor accepts both). Hash covers the bytes only when active.
3. Tests: round trip, rejection of bad bytes, classic snapshot length and hash unchanged (compare with a hash taken before the change on a fixed seed), extended hash differs when one record byte differs.

## Do not
- Do not edit files outside `scope:`.
- Do not route input yet (E6.c).
- Do not change the classic snapshot layout or size.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~HumanControlTests|FullyQualifiedName~MatchStarterTests|FullyQualifiedName~PauseFlowTests"
```
Expected: all pass; the classic hash test proves no change.

## Done when
- [x] Verify passes; classic tests named there unchanged.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E6.b: …`.
