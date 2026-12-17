---
id: E30.c
title: "Server: spectator role (choice, limit, mid-match join, list ↔ spectators)"
status: todo
estimate: 60m
depends: E30.b
scope: src/Game.Net/Server/; src/Game.Net/Lobby/; src/Kunio.Game.Server/; tests/Game.Net.Tests/; tasks/E30-updates-spectators/c-server-spectators/
owner:
needs:
---

# E30.c Server: spectator role (choice, limit, mid-match join, list ↔ spectators)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The server keeps spectators apart from the list: Hello role wish, `--max-players 32` and `--max-spectators 16`, actions 11/12 with the version and gameplay-hash check, a spectator joining during a match gets Start and State, sends no inputs or commands.

## Context
docs/UPDATES.md §1 (who can do what), §5. Today a player left in the list watches; this makes watching a role.

## Read first
- `ServerCore`, `Lobby` (list, draft), `ServerHandshake` (Full), `PlayerSessions` (Start + State on reconnect).
- docs/UPDATES.md §5.

## Steps
1. Role per player (Player, Spectator); assigned after PeerInfo from the wish and §1 (a client that cannot play is a spectator whatever it wished).
2. Limits; Reject(Full) when the wished role and the other one are full.
3. Actions 11/12 (11 refused for a human holding a position in Match/Result; 12 refused unless it could play).
4. Mid-match join: Start + State, then Confirmed; spectators are ignored by health, pause, votes and "present".
5. Tests in ServerCore tests: limits, switch, refusal, mid-match join receives State.

## Do not
- Do not edit files outside `scope:`.
- No client UI (E30.d).

## Verify
`python scripts/task.py test Game.Net.Tests "Spectator"`; expected: all pass.

## Done when
- [ ] The goal holds; tests pass.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E30.c: …`.
