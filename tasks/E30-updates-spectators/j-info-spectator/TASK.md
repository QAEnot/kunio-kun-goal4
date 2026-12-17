---
id: E30.j
title: "Info spectator: RoomInfo from the server, the client info screen"
status: done
estimate: 60m
depends: E30.d, E30.g, E30.h
scope: src/Game.Net/Server/; src/Game.Net/Messages/RoomInfoRecord.cs; godot/Scripts/Net/; godot/Scripts/Ui/; data/text/; docs/UPDATES.md; tests/Game.Net.Tests/; tasks/E30-updates-spectators/j-info-spectator/
owner:
needs:
---

# E30.j Info spectator: RoomInfo from the server, the client info screen

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A client of another protocol or simulation that declined (or could not take) the update watches the room as an info spectator: the server sends RoomInfo on change (≤ 1/s), the client draws it on the waiting screen (teams, score, clock, half, names, phase).

## Context
docs/UPDATES.md §5 (field ids). Extensible: unknown fields skipped.

## Read first
- docs/UPDATES.md §2, §5; the waiting screen (E30.e).

## Steps
1. Server: a floor-only peer state (only frozen messages go to it), RoomInfo built from the lobby and the match.
2. Client: floor-only session, the info screen on the waiting screen.
3. Tests: RoomInfo built from a lobby and from a match; a client ignores an unknown field.

## Do not
- Do not edit files outside `scope:`.

## Verify
`python scripts/task.py test Game.Net.Tests "RoomInfo"`; expected: all pass.

## Done when
- [x] The goal holds; tests pass.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.j: …`.
