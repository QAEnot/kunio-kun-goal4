---
id: E29.d
title: "Game.Net: admin room and match actions"
status: done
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
unlock the room, max players, rename the room (LobbyState at once), next game / new series in the Result phase, and the
handshake admission hook `ServerHandshake.Admission(name, address)` (docs/ADMIN.md §6) that the lock and E29.f's bans use.

## Context
docs/ADMIN.md §5 says which action is allowed in which phase. Match changes go through `ServerCore.Schedule(Command)`
(ReleasePause, EndBreak) so every client gets them in Confirmed.

## Read first
- `docs/ADMIN.md`; `Lobby.Edit` (Settings), `Lobby.CanStart`, `Lobby.AbandonMatch`; `ServerCore.Schedule`, held breaks;
  `ServerHandshake.MaxPlayers`.

## Steps
1. The actions with phase checks and audit log lines.
2. Force start: the same start path as LobbyRequest StartMatch, skipping only the ready check (kit clash still refuses).
3. Admission hook asked on Hello; lock refuses new players with Reject(Full) until protocol 7 (E29.i adds `Locked`); reconnects
   with a kept token still pass. `Lobby.RoomName` settable (validated ≤ 32 UTF-8 bytes), broadcast in LobbyState.
4. Tests per action, including refusals in the wrong phase and a reconnect into a locked room.

## Do not
- Do not change the protocol (E29.i adds the close reasons and ServerNotice).

## Verify
`python scripts/task.py test Game.Net.Tests "AdminRoom|ServerCore|Lobby"`.

## Done when
- [ ] Actions and tests pass; `NOTES.md`; committed with `E29.d: …`.
