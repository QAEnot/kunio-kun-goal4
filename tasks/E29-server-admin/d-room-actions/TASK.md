---
id: E29.d
title: "Game.Net: admin room and match actions"
status: todo
estimate: 60m
depends: E29.c
scope: src/Game.Net/Server/Admin/; src/Game.Net/Server/ServerCore.cs; src/Game.Net/Lobby/Lobby.cs; src/Game.Net/Auth/ServerHandshake.cs; tests/Game.Net.Tests/Server/Admin/; tasks/E29-server-admin/d-room-actions/
owner:
assignee: claude
needs:
---

# E29.d Admin room and match actions

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
More `AdminAction`s: match settings (the Room's MenuEdit Settings fields), reset the draft, force start (in Tactics without every
ready), abort the match (no result, phase Room, series kept, as `Lobby.AbandonMatch`), release a pause, end a held break, lock or
unlock the room (new handshakes get Reject(Full) or a new reason decided in docs/ADMIN.md), max players.

## Context
docs/ADMIN.md §5 says which action is allowed in which phase. Match changes go through `ServerCore.Schedule(Command)`
(ReleasePause, EndBreak) so every client gets them in Confirmed.

## Read first
- `docs/ADMIN.md`; `Lobby.Edit` (Settings), `Lobby.CanStart`, `Lobby.AbandonMatch`; `ServerCore.Schedule`, held breaks;
  `ServerHandshake.MaxPlayers`.

## Steps
1. The actions with phase checks and audit log lines.
2. Force start: the same start path as LobbyRequest StartMatch, skipping only the ready check (kit clash still refuses).
3. Lock: `ServerHandshake` refuses new players while locked; reconnects with a kept token still pass.
4. Tests per action, including refusals in the wrong phase and a reconnect into a locked room.

## Do not
- Do not change the protocol unless docs/ADMIN.md asks for a new CloseReason (then bump nothing here: write it under Handoff for E29.i).

## Verify
`python scripts/task.py test Game.Net.Tests "AdminRoom|ServerCore|Lobby"`.

## Done when
- [ ] Actions and tests pass; `NOTES.md`; committed with `E29.d: …`.
