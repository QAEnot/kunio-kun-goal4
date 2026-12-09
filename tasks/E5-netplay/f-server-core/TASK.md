---
id: E5.f
title: Server core: step clock, input arbiter, confirmed broadcast, hashes
status: done
estimate: 60m
depends: E5.d, E5.e
scope: src/Game.Net/Server/; src/Game.Net/Simulation/; src/Game.Net/Lobby/; src/Game.Net/Messages/; tests/Game.Net.Tests/Server/; tests/Game.Net.Tests/Lobby/; tests/Game.Net.Tests/Messages/; docs/NETPLAY.md; docs/DECISIONS.md; tasks/E5-netplay/f-server-core/
owner:
assignee: claude
needs: rom
---

# E5.f Server core: step clock, input arbiter, confirmed broadcast, hashes

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2 (developer, 2026-12-08: take epic E5 now).

## Goal
`ServerCore` runs the authoritative match: exact step clock, input collection per slot with the deadline rule, Confirmed broadcast with redundancy and a hash every 20 steps (NETPLAY.md §6, §3).

## Context
Same class for the dedicated server (E5.l) and the in-client host (E5.m). It owns a `ClassicMatch` and a mode adapter (classic: 4 pads from `SlotOfPad`).

## Read first
- `docs/NETPLAY.md` (whole), `tasks/E5-netplay/GROUP.md` §1, §3, §6; `src/Game.Core/ClassicMatch.cs`; `godot/Scripts/Loop/NesClock.cs` (exact clock arithmetic to copy, not reference)

## Steps
1. `StepClock.cs`: due time of step k from the frames per step (`max($05E6,1)`), integer units of 1/600 988 µs.
2. `ServerCore.cs`: `Tick(nowMs)` — receive Input (keep per slot the bytes per step), at `due(k) + 1 step` confirm k (missing → last confirmed byte of the slot), map 12 slot bytes to 4 pads, `match.Step`, send Confirmed (the last 8 steps) to every peer, every 20th step add `Hash()`.
3. Integrates `ServerHandshake` and `Lobby`; Start creates the match from options (or a development capture state) and sends its hash.
4. Tests with `MemoryTransport` and fake clients: `LateInputIsReplacedByPrediction`, `ConfirmedCarriesRedundantSteps`, `HashEveryTwentySteps`, `ServerSimulationMatchesOfflineReplay` (same inputs offline via `ClassicMatch` → same hashes; ROM-skippable).

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).
- Do not wait for a slow client: the deadline rule always confirms.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~Server"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all server-core tests pass.

## Done when
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E5.f: <summary>`.
