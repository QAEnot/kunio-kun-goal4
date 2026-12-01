---
id: E13.d
title: Overtime: two extra halves when the score is level
status: done
estimate: 60m
depends: E13.b, E12.d
scope: src/Game.Core/Flow/Overtime.cs; tests/Game.Core.Tests/Flow/OvertimeTests.cs; E13-game-flow/d-overtime/
owner:
assignee: claude
needs: rom
---

# E13.d Overtime: two extra halves when the score is level

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
With overtime on, a level score at full time starts two more halves of the configured length (default 30 s, 30 s-2 min), numbered 3 and 4 on the HUD; the kickoff and side change follow T358.

## Context
Developer's rule, 2026-11-25. E12.d documents T358's overtime.

Developer (2026-12-01): both halves are always played out (no golden goal); default 30 s. T358: halves 2 and 3 in `$0559`, kickoff alternates, the tactics
menu between halves (T358-MATCH.md).

## Read first
- `research/notes/T358-MATCH.md`; Core's match clock (`ClassicMatchClock`) and half-time flow.

## Steps
1. Hook the end-of-match check; set the clock for the extra halves; keep the original half-time screens out (new flow).
2. Oracle test against T358 traces of a tied match.

## Do not
- Do not change matches with overtime off (the classic hash stays).

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [x] Halves, clocks and kickoffs as in T358's run; no step-by-step trace (NOTES.md).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E13.d: …`.
