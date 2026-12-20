---
id: E32.n
title: Prioritize ball carrier input over team requests in online play
status: done
estimate: 45m
depends: E32.m
scope: src/Game.Core/; src/Game.Net/Simulation/ClassicNetMatch.cs; godot/Scripts/Net/NetMatchRunner.cs; tests/Game.Core.Tests/; tests/Game.Net.Tests/; docs/DECISIONS.md; docs/NETPLAY.md; tasks/E32-t358-skills/n-net-owner-input/
owner:
assignee: codex
needs:
---

# E32.n Online ball carrier input

## Goal
Use the carrier's actions immediately on possession, even with a stale team request target.

## Context
The developer reports the open-mouth call instead of a kick in network games.

## Read first
- ClassicPadRouter, ClassicAiTeam, ClassicActionTransition, ClassicNetMatch and NetMatchRunner.

## Steps
1. Reproduce the first poll after gaining possession.
2. Prioritize ownership in network matches and synchronize the client picture.
3. Cover offline and off-ball controls, bump the simulation version and record evidence.

## Do not
Change the ROM, off-ball requests or offline rules.

## Verify
- `python scripts/task.py test Game.Core.Tests "OwnerInputTests|SimulationVersionTests|ReceptionTests|HumanWindowTests"`
- `python scripts/task.py test Game.Net.Tests "ClassicNetMatchTests|RollbackSessionTests"`
- Godot smoke via task runner.

## Done when
- [ ] The online player's first kick or pass is no longer a call.
- [ ] Tests cover both skill settings and offline behaviour.
