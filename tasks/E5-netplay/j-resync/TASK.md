---
id: E5.j
title: Desync detection and resync
status: deferred
estimate: 45m
depends: E5.i
scope: src/Game.Net/Resync/; src/Game.Net/Server/ServerCore.cs; src/Game.Net/Client/Rollback/RollbackSession.cs; tests/Game.Net.Tests/Resync/; tasks/E5-netplay/j-resync/
owner:
assignee:
needs:
---

# E5.j Desync detection and resync

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2: deferred until M1 is done (the coordinator sets `status: todo` and `assignee:` then).

## Goal
A client whose confirmed hash differs requests and loads the server state and continues; more than 3 resyncs in 60 s disconnect it (NETPLAY.md §8).

## Context
Protects against build or content differences that the hash check in the lobby missed.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §8

## Steps
1. Client: compare hashes at every hashed step; send `ResyncRequest`; on `State`, load it as the confirmed snapshot and re-simulate the predicted steps.
2. Server: answer with its RAM at the latest confirmed step; count resyncs per client.
3. Tests: inject a RAM corruption into one client (flip a byte) → resync within 20 steps and equal hashes afterwards; repeated corruption → `Reject(Desync)` after the 4th.

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Resync"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all resync tests pass; the simulation tests still pass.

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.j: <summary>`.
