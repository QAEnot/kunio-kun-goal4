---
id: E5.m
title: Godot host and join screens, in-client host
status: deferred
estimate: 60m
depends: E5.i, E5.k
scope: godot/Scripts/Net/; godot/Scenes/Lobby.tscn; godot/Scenes/Join.tscn; tasks/E5-netplay/m-godot-netplay/
owner:
assignee:
needs:
---

# E5.m Godot host and join screens, in-client host

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2: deferred until M1 is done (the coordinator sets `status: todo` and `assignee:` then).

## Goal
From the boot screen a player hosts (starts `ServerCore` in-process and joins it) or joins by IP + key, sees the lobby, takes a slot, gets ready and plays the match through `RollbackSession`.

## Context
Uses the E4.4 loop (`MatchRunner`/`IFrameSource`) with `RollbackSession.PresentRam` instead of a local `ClassicMatch`.

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §5, §10; `godot/Scripts/Loop/MatchRunner.cs`, `godot/Scripts/Input/PadReader.cs`

## Steps
1. `Join.tscn`: host field, port, key (masked), name; `Lobby.tscn`: 12 slots, pad assignment (host), ready, hash mismatch warning.
2. `NetMatchRunner.cs`: like `MatchRunner` but steps `RollbackSession`; shows RTT, delay, rollbacks.
3. Host button: `ServerCore` on a free local port, join over loopback.
4. Smoke: `--smoke-netplay` hosts and joins two in-process clients for 10 s and prints `KUNIO SMOKE NETPLAY hashes-equal`.

## Do not
- Do not put protocol logic into the client scripts (it lives in `src/Game.Net`).

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: the Godot smoke prints `KUNIO SMOKE NETPLAY hashes-equal`; describe a two-machine LAN test in NOTES.md if possible.

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.m: <summary>`.
