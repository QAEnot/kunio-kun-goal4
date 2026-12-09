---
id: E5.i
title: End-to-end netplay simulation: 12 clients, latency and loss
status: done
estimate: 60m
depends: E5.f, E5.g, E5.h
scope: tests/Game.Net.Tests/Simulation/; src/Game.Net/Client/MatchClient.cs; docs/NETPLAY.md; tasks/E5-netplay/i-simulation/
owner:
assignee: claude
needs: rom
---

# E5.i End-to-end netplay simulation: 12 clients, latency and loss

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2 (developer, 2026-12-08: take epic E5 now).

## Goal
A deterministic test runs a server and 2..12 clients over `MemoryTransport` with 30–80 ms latency, jitter and 2 % loss for 2000 steps and proves that every client's confirmed state hashes equal the server's.

## Context
The acceptance test of the netcode before any real network or UI.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md`; the E5.b..E5.h classes

## Steps
1. `NetplaySimulationTests.cs`: seeded random pads per client (like `HeadlessMatchRunTests.SeededPads`), virtual clock stepping 1 ms.
2. Scenarios: 2 clients 30 ms; 4 clients 30–80 ms + 2 % loss; 12 clients (4 with pads, 8 spectators) 80 ms + 15 ms jitter + 5 % loss.
3. Assert: all confirmed hashes equal the server's at every 20th step; no client held more than 1 % of steps; print rollbacks per client and re-simulated steps. ROM-skippable (`LocalAssets`).

## Do not
- Do not weaken the scenarios to pass: fix the code in the owning leaf's files and say so in NOTES.md.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Simulation"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: the three scenarios pass and print their rollback statistics.

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.i: <summary>`.
