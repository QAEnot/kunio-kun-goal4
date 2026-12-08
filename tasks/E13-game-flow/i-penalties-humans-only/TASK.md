---
id: E13.i
title: Penalties: only humans kick for a team with humans, a human keeps goal against the CPU
status: done
estimate: 60m
depends: E13.e, E6.f
scope: src/Game.Core/Flow/Penalties.cs; src/Game.Core/Flow/HumanWindow.cs; tests/Game.Core.Tests/Flow/PenaltiesTests.cs; tests/Game.Core.Tests/Flow/HumanPenaltyTests.cs; docs/EXECUTION_PLAN.md; research/notes/T358-PENALTIES.md; research/notes/TWELVE_PLAYERS.md; tasks/E13-game-flow/i-penalties-humans-only/
owner:
assignee: claude
needs: rom
---

# E13.i Penalties: only humans kick for a team with humans, a human keeps goal against the CPU

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In a shootout bots never kick for a team that has humans: its humans take every kick (one human kicks all of them). When a team
without humans (CPU) kicks against a team with humans, a human of that team keeps goal, as in T358.

## Context
Developer, 2026-12-08: "Удары наносят только игроки, боты удары не наносят. То есть все слоты ударов заполняются игроками. Если пенальти
между игроком и cpu задано изначально, то игрок занимает все слоты на удары, при этом когда очередь cpu пробивать команде игрока -
вратарём будет играть игрок." Replaces the 2026-12-02 rule "one human: the human and a bot in turn" (E13.e) and the AI keeper when
the keeper's position has no human (E13.e, E6.f).

## Read first
- `src/Game.Core/Flow/Penalties.cs`, `src/Game.Core/Flow/HumanWindow.cs` (shootout residents).
- `research/notes/T358-PENALTIES.md` ("the defending human has the goalkeeper").

## Steps
1. `Penalties.Kicker`: a team with humans kicks with its humans in a circle; without humans, the bots in slot order.
2. Keeper: classic pads: the pad of the keeper's position, else the defending team's lowest pad; extended: `Penalties.KeeperHuman`
   (the keeper's human, else the side's captain), and `HumanWindow.Resident` lends that human's record to the keeper's slot.
3. Update the tests and the rule texts.

## Do not
- Do not edit files outside `scope:`. Do not change the classic 10-kick series (no `MatchRules`).

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~Penalt|FullyQualifiedName~HumanWindowTests|FullyQualifiedName~HumanSetupTests|FullyQualifiedName~HumanControlTests"
```
Expected: all pass.

## Done when
- [x] Verify passes.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E13.i: …`.
