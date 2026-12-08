---
id: E6.i
title: Soak: 12-human matches to the end, determinism and snapshot round trips
status: todo
estimate: 60m
depends: E6.e, E6.f, E6.g
scope: tests/Game.Core.Tests/Flow/TwelveSoakTests.cs; research/notes/TWELVE_PLAYERS.md; tasks/E6-twelve-players/i-soak/
owner:
assignee: claude
needs: rom
---

# E6.i Soak: 12-human matches to the end, determinism and snapshot round trips

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `research/notes/TWELVE_PLAYERS.md`.

## Goal
Seeded random 6 v 6, 4 v 2 and 1 v 3 matches with overtime and penalties run to the end without stalls or exceptions; two runs give equal hashes every step; save/load at random steps continues identically. Oddities of the AI with humans on positions 1-4 are listed in the note.

## Context
Design §5: AI shortcuts written for humans on 0/1/$0A/$0B only. The E6.a probe ran 2 v 2 only.

## Read first
- `research/notes/TWELVE_PLAYERS.md` (the design, sections named below).
- §5.
- `tests/Game.Core.Tests/Flow/OvertimeTests.cs` (seeded runs, snapshot round trips).

## Steps
1. Seeded inputs per human (hold patterns lasting 4-30 steps, A/B presses), 6 seeds per line-up.
2. Each run: to `Over`, step limit 60000; record stalls (same sub-screen > 3000 steps), hash every 100 steps of a second run, snapshot round trips at 5 random steps.
3. Count per run: AI passes to a human object, team orders addressed to human objects; add the numbers to the note §5.

## Do not
- Do not edit files outside `scope:`.
- Keep the test under 60 s (filter-friendly); no full suite.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~TwelveSoakTests"
```
Expected: all pass; numbers in the note.

## Done when
- [ ] Verify passes; classic tests named there unchanged.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E6.i: …`.
