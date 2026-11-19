---
id: E5.k
title: Leave, disconnect handling and reconnect
status: deferred
estimate: 45m
depends: E5.j
scope: src/Game.Net/Server/Sessions/; tests/Game.Net.Tests/Reconnect/; tasks/E5-netplay/k-reconnect/
owner:
assignee:
needs:
---

# E5.k Leave, disconnect handling and reconnect

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2: deferred until M1 is done (the coordinator sets `status: todo` and `assignee:` then).

## Goal
Leave and silent disconnects follow NETPLAY.md §9 (repeat last input 1 s, then neutral), and a client reconnects within 60 s with its token and gets its slot back.

## Context
Netplay over real networks loses connections; the match must go on.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §9

## Steps
1. `Sessions/PlayerSessions.cs`: tokens, last-seen times, slot ownership; disconnected slot input policy.
2. Reconnect: token check, `State` + inputs since, slot returned from the next unconfirmed step.
3. Tests: silent drop → neutral input after 20 steps; reconnect after 10 s → same slot, hashes equal; wrong token → `Reject`.

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Reconnect"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all reconnect tests pass.

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.k: <summary>`.
