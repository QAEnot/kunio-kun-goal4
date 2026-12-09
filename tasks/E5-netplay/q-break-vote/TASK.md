---
id: E5.q
title: Break vote for absent players and the everybody-gone timer
status: done
estimate: 45m
depends: E5.k
scope: src/Game.Net/Server/; tests/Game.Net.Tests/Server/; tasks/E5-netplay/q-break-vote/
owner:
assignee: claude
needs:
---

# E5.q Break vote for absent players and the everybody-gone timer

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/NETPLAY.md`.
Milestone M2 (developer, 2026-12-08: take epic E5 now).

## Goal
NETPLAY.md §10 (developer 2026-12-09): in a held break a team with a stalled, away or disconnected human votes (CommandRequest 5
BreakVote: 1 wait, 0 go on); a majority of its present humans decides, no majority means wait, and while a team waits the break
limit does not end the break. With no human connected the server keeps the match 5 minutes, then ends it (no result) and closes
the room.

## Context
Follows the slot keeping of E5.k (a disconnected slot ends after 5 minutes, which bounds the wait).

## Read first
- `docs/NETPLAY.md` §8, §10; `src/Game.Net/Server/ServerCore.cs`

## Steps
1. BreakVote in `MatchCommands`/`ServerCore` (lobby bookkeeping, not in the confirmed history).
2. Everybody-gone timer.
3. Tests: `MajorityGoOnEndsTheWait`, `TieWaits`, `WaitOutlastsTheBreakLimit`, `WaitEndsWhenTheSlotIsFreed`,
   `EverybodyGoneEndsTheMatchAfterFiveMinutes`, `ReturnBeforeFiveMinutesContinues`.

## Do not
- Do not reference Godot or any engine type from `src/Game.Net` (engine independence, AGENTS.md).

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Net.Tests -c Release --filter "FullyQualifiedName~BreakVote|FullyQualifiedName~EverybodyGone"
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
python scripts/tasks.py --check
```
Expected: all tests pass.

## Done when
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E5.q: <summary>`.
