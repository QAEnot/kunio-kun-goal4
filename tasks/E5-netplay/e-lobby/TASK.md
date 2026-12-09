---
id: E5.e
title: Lobby state machine (slots, pads, ready, pack hash)
status: done
estimate: 45m
depends: E5.c
scope: src/Game.Net/Lobby/; src/Game.Net/Messages/; tests/Game.Net.Tests/Lobby/; tests/Game.Net.Tests/Messages/; docs/NETPLAY.md; tasks/E5-netplay/e-lobby/
owner:
assignee: claude
needs:
---

# E5.e Lobby state machine (slots, pads, ready, pack hash)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2 (developer, 2026-12-08: take epic E5 now).

## Goal
`Lobby` holds the 12 slots, the pad assignment, ready flags and each peer's gameplay hash, applies `LobbyRequest`s with the rules of NETPLAY.md §5 and produces `LobbyState` revisions.

## Context
Pure state machine (no transport): the server core (E5.f) feeds it requests and broadcasts its state.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §5, `docs/CONTENT_PACKS.md` §6

## Steps
1. `Lobby.cs`: `Join(playerId, name)`, `SetPeerInfo(playerId, hash)`, `Apply(playerId, LobbyRequest) : bool`, `CanStart(out string reason)`, `State : LobbyState` (revision +1 on each change).
2. Rules: a mismatched hash cannot take a slot; one slot per player; only the host assigns pads (4 pads, each to at most one slot); start needs every pad slot taken and ready.
3. Tests: one per rule plus `RevisionIncrements` and a 12-player scenario.

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Lobby"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all lobby tests pass.

## Done when
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E5.e: <summary>`.
