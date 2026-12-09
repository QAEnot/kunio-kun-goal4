---
id: E5.k
title: Leave, disconnect handling and reconnect
status: todo
estimate: 60m
depends: E5.j, E5.p
scope: src/Game.Net/Server/Sessions/; tests/Game.Net.Tests/Reconnect/; tasks/E5-netplay/k-reconnect/
owner:
assignee: claude
needs:
---

# E5.k Leave, disconnect handling and reconnect

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2 (developer, 2026-12-08: take epic E5 now).

## Goal
Leave and disconnects follow NETPLAY.md §10 (developer 2026-12-09): quitting frees the slot at once; a disconnected human's slot is kept 5 minutes and a reconnect with the token gets it back unless the captain (or its successor) put another human there (then it returns as a reserve); captain replacement by SetController in a pause or break. The break vote and the everybody-gone timer are E5.q.

## Context
Netplay over real networks loses connections; the match must go on.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §9

## Steps
1. `Sessions/PlayerSessions.cs`: tokens, last-seen times, slot ownership; disconnected slot input policy.
2. Reconnect: token check, `State` + inputs since, slot returned from the next unconfirmed step.
3. Replacement (captain's SetController).
3a. Players: a dropped player stays listed (health 3, shown disabled) while its slot is kept; flag bit 3 "waiting to join" for a
   human active again whose position the AI still plays (developer 2026-12-09).
4. Tests: reconnect after 10 s → same slot, hashes equal; after 5 min → slot freed; replaced meanwhile → reserve; quit → freed at once; wrong token → `Reject`.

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
