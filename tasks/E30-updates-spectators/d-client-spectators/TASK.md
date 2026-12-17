---
id: E30.d
title: "Client: spectator flow (join choice, lobby, badge, match view)"
status: done
estimate: 60m
depends: E30.c, E30.e
scope: godot/Scripts/Net/; godot/Scripts/Ui/; src/Game.Presentation/; src/Game.Net/Client/NetClient.cs; tests/Game.Net.Tests/Client/NetClientSpectatorTests.cs; data/text/; tasks/E30-updates-spectators/d-client-spectators/; tasks/E30-updates-spectators/l-waiting-wiring/; tasks/E30-updates-spectators/GROUP.md; tasks/E30-updates-spectators/k-smoke/TASK.md
owner:
needs:
---

# E30.d Client: spectator flow (join choice, lobby, badge, match view)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The player chooses «Играть» / «Смотреть» on the join screen; the lobby shows the spectators with their count and the buttons «В зрители» / «В список»; a spectator sees the match with a «Зритель» badge, no pause, and joins a running match.

## Context
docs/UPDATES.md §5. RU/EN strings.

## Read first
- The join screen and the lobby screens in `godot/Scripts`, the network session (Players handling).

## Steps
1. Join screen choice → Hello role wish.
2. Lobby: the spectators block (names, n / 16), buttons 11/12 (disabled with a reason when versions or the hash differ).
3. Match view: badge, inputs not sent, Start ignored.
4. Mid-match join: build from Start + State (as reconnect).
5. Quick smoke: a bot joins as a spectator, sees the match.

## Do not
- Do not edit files outside `scope:`.

## Verify
`python scripts/task.py test Game.Net.Tests "Spectator"` and a client smoke (`python scripts/task.py finish` rebuilds the client); expected: all pass.

## Done when
- [ ] The goal holds; tests pass.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E30.d: …`.
