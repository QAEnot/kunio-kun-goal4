---
id: E13.f
title: Pause: who paused, 5-second countdown after resume
status: todo
estimate: 60m
depends: E13.b, E12.d
scope: src/Game.Core/Flow/PauseFlow.cs; tests/Game.Core.Tests/Flow/PauseFlowTests.cs; E13-game-flow/f-pause/
owner:
assignee: claude
needs: rom
---

# E13.f Pause: who paused, 5-second countdown after resume

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A pause records which player pressed Start; resuming counts 5 seconds down before play continues (developer, 2026-11-25). The HUD shows "Pause" + the player, then the countdown.

## Context
The original pause is 07:C615/CB5F (Core). T358 adds the owner and the countdown (E12.d).

Developer (2026-12-01): the countdown as in T358 (4-3-2-1, 64 logic steps, 16 a digit; replaces 5 s); only the player who paused resumes; if that player
has disconnected, the captains may.

## Read first
- `src/Game.Core/ClassicMatchStep.cs` `Play`/`Pause`; `research/notes/T358-MATCH.md`.

## Steps
1. State: paused-by (slot), countdown frames; only the pausing player or any player resumes (as T358).
2. Tests and a T358 trace comparison; netplay: the pause is an input like any other (deterministic).

## Do not
- Do not stop the sound driver differently from the ROM (E4.11).

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [ ] Pause owner and countdown tested.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E13.f: …`.
