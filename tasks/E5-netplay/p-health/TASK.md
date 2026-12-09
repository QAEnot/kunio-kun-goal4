---
id: E5.p
title: Player health states and AI take-over
status: done
estimate: 45m
depends: E5.f
scope: src/Game.Net/Server/Health/; src/Game.Net/Server/ServerCore.cs; src/Game.Net/Server/ServerOptions.cs; src/Game.Net/Simulation/; src/Game.Net/Messages/LobbyMessages.cs; tests/Game.Net.Tests/Server/ServerCoreTests.cs; tests/Game.Net.Tests/Messages/MessageCodecTests.cs; docs/NETPLAY.md; docs/DECISIONS.md; tests/Game.Net.Tests/Server/Health/; tasks/E5-netplay/p-health/
owner:
assignee: claude
needs:
---

# E5.p Player health states and AI take-over

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2. Developer, 2026-12-09: tell a frozen game from a player who left the PC; the match never hangs.

## Goal
The server keeps a health state per human (active, stalled, away, disconnected; NETPLAY.md §10) from Input and Ping, sends it in
Players (flags bits 1-2), gives the position to the AI with SetController and gives it back when the human is active again.

## Context
Thresholds (developer 2026-12-09): stalled after 1 s without Input or step progress while Ping arrives; away after 60 s of play
without button changes (not in a pause or break) or on the player's request; disconnected after 5 s without packets. Slot keeping,
reconnect and replacement are E5.k.

## Read first
- `docs/NETPLAY.md` §3, §8, §10; `src/Game.Net/Server/ServerCore.cs`

## Steps
1. `Health/PlayerHealth.cs`: per-human tracker fed with Input, Ping (client step) and the server time; `State`, transitions.
2. `ServerCore`: SetController(AI) at the next unconfirmed step on leaving *active*, SetController(human) on return; Players
   flags bits 1-2 broadcast on change.
3. Tests: `StalledAfterOneSecondAndBack`, `AwayAfterSixtySecondsOfPlayOnly`, `DisconnectedAfterFiveSeconds`,
   `TakeOverAndGiveBackAreCommands` (FakeMatch), `PlayersFlagsCarryHealth`.

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Health"
python scripts/tasks.py --check
```
Expected: all health tests pass.

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.p: <summary>`.
