---
id: E29.c
title: "Game.Net: admin player actions"
status: todo
estimate: 60m
depends: E29.b
scope: src/Game.Net/Server/Admin/; src/Game.Net/Server/ServerCore.cs; src/Game.Net/Lobby/Lobby.cs; src/Game.Net/Server/Sessions/; tests/Game.Net.Tests/Server/Admin/; tasks/E29-server-admin/c-player-actions/
owner:
assignee: claude
needs:
---

# E29.c Admin player actions

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
`ServerCore.Admin(AdminAction)` applies the operator's player actions with host authority without being a player in the room:
kick (with a reason in the log), make host, make captain (the E24 handover rules), return to the list (spectate), free a kept slot.
Each returns ok or a reason.

## Context
Today only the host player can kick (`LobbyAction.Kick`), and only the captain can hand over captaincy. The operator acts from
outside the room (docs/ADMIN.md §5 phase rules). Bans (E29.f) call kick after adding the entry.

## Read first
- `docs/ADMIN.md`; `Lobby.Apply` (Kick, GiveCaptaincy, Return), `Lobby.SetHost`, `Lobby.Leave`; `ServerCore.OnKicked`;
  `PlayerSessions` (kept slots); NETPLAY.md §5 (captain succession), §10 (kept slots, replacement).

## Steps
1. `AdminAction` records (Kick(id, reason), SetHost(id), SetCaptain(id), ToList(id), FreeSlot(number)).
2. Lobby methods for the operator (no acting player id): reuse the existing rule code paths, broadcast LobbyState as usual. In a
   match, a captain change and ToList follow the same rules as a quit (AI takes the position, SetController commands).
3. Every applied action raises `Log` with an `admin:` audit line.
4. Tests: kick in Room and in Match (Reject(Kicked), AI takes over), host and captain changes, free a kept slot (the reconnect then
   gets Reject(NotAllowed) as an unknown token), refusals with reasons.

## Do not
- Do not change the protocol or the player-side rules.

## Verify
`python scripts/task.py test Game.Net.Tests "AdminPlayer|Lobby|Reconnect"`.

## Done when
- [ ] Actions and tests pass; `NOTES.md`; committed with `E29.c: …`.
