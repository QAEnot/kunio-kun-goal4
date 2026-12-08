---
id: E6.g
title: Controller changes during a match as step commands
status: todo
estimate: 60m
depends: E6.d
scope: src/Game.Core/Flow/HumanCommands.cs; src/Game.Core/ClassicMatch.cs; tests/Game.Core.Tests/Flow/HumanCommandsTests.cs; tasks/E6-twelve-players/g-commands/
owner:
assignee: claude
needs: rom
---

# E6.g Controller changes during a match as step commands

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `research/notes/TWELVE_PLAYERS.md`.

## Goal
`ClassicMatch` applies controller commands before a step: position → human n or AI (disconnect, SELECT held 10 s in pause), and the captain's position swaps in pause or half break; the result is in the snapshot and hash.

## Context
Developer 2026-11-27 / 12-01: free and disconnected places are played by the AI; changes only in pause or half break, as server commands at a given step (E5 sends them). Design §3.5.

## Read first
- `research/notes/TWELVE_PLAYERS.md` (the design, sections named below).
- `src/Game.Core/Flow/MatchRules.cs` (`WriteLineup`, `EndBreak`), `PauseFlow.cs`, `ClassicMatch.ReleasePause` (the pattern: a state change all peers apply at the same step).

## Steps
1. `HumanCommands.SetController(match, position(team, slot), byte human /*0 = AI*/)`; `Swap(team, slotA, slotB)` in pause/break only (throws otherwise, except AI hand-over, allowed any time).
2. Apply: `HumanControl`, `$0650` bit 7 (respect a running set-piece hand-over from E6.e and `$068C/$068D`), resident captain slots; a new captain when the captain leaves (lowest human number of the team).
3. Tests: hand-over mid-play keeps the match running to the end; snapshot round trip after commands; hash changes.

## Do not
- Do not edit files outside `scope:`.
- No network code (E5).

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~HumanCommandsTests"
```
Expected: all pass.

## Done when
- [ ] Verify passes; classic tests named there unchanged.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E6.g: …`.
