---
id: E13.b
title: Start a match from MatchConfig without the original menus
status: done
estimate: 60m
depends: E13.a
scope: src/Game.Core/Flow/MatchStarter.cs; tests/Game.Core.Tests/Flow/MatchStarterTests.cs; E13-game-flow/b-start-from-config/
owner:
assignee: claude
needs: rom
---

# E13.b Start a match from MatchConfig without the original menus

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`MatchStarter.Start(MatchConfig, rom)` builds the RAM of the first match step: teams, sides (host left), humans/CPU per slot, time, weather, humidity, ground. It equals what the original/T358 menus produce for the same choices where those exist.

## Context
E3 built the start path through the original menus (`StartRoutes`, `ClassicStartDefaults`); E12.b maps every T358 setting to RAM.

## Read first
- `src/Game.Core/Start/` (E3 start-state builder); `research/notes/T358.md`.

## Steps
1. Build from the E3 defaults and apply each setting at its RAM bytes.
2. Test: for the original menu choices the RAM equals `StartRoutes` captures; for T358-only settings it equals T358 traces.
3. Host side: swap the team sides without changing pad → player mapping or numbering.

## Do not
- Do not run the original menu code to get there.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [x] Start state equals the original menus for every setting they share; T358 field bytes compared, host side not (NOTES.md).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E13.b: …`.
