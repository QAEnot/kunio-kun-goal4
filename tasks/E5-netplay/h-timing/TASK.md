---
id: E5.h
title: Client clock sync, lead control and adaptive input delay
status: done
estimate: 45m
depends: E5.g
scope: src/Game.Net/Client/Timing/; src/Game.Net/Client/Rollback/RollbackSession.cs; docs/NETPLAY.md; tests/Game.Net.Tests/Client/Timing/; tasks/E5-netplay/h-timing/
owner:
assignee: claude
needs:
---

# E5.h Client clock sync, lead control and adaptive input delay

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2 (developer, 2026-12-08: take epic E5 now).

## Goal
`ClientTiming` estimates RTT, jitter and the server clock from Ping, computes the target lead and the input delay d with hysteresis, and stretches the local step clock by at most ±2 % (NETPLAY.md §6).

## Context
Keeps inputs arriving before the server deadline without visible jumps.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §6

## Steps
1. `ClientTiming.cs`: `OnPong(sentMs, serverMs, receivedMs)`, `Rtt`, `Jitter`, `ServerNowMs(localMs)`, `TargetLead`, `InputDelay` (0 when RTT ≤ 80 ms and jitter ≤ 15 ms, else 1; changes only after 2 s), `StepPeriodScale` in [0.98, 1.02].
2. Tests with synthetic ping series: `StableLinkGivesDelayZero` (RTT 40 ms), `SlowLinkGivesDelayOne` (RTT 120 ms), `HysteresisIgnoresShortSpikes`, `LeadConverges` (simulated 5000 steps, lead error ≤ 1 step after 10 s), `ScaleIsBounded`.

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Timing"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all timing tests pass.

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.h: <summary>`.
