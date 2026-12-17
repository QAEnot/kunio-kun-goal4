---
id: E31.f
title: "Debug room: the player decides for everybody in the lobby; ping and loss changed in the lobby"
status: todo
estimate: 90m
depends: E31.e
scope: godot/Scripts/Net/; godot/Scripts/Ui/Screens/; src/Game.Net/Client/; tests/Game.Net.Tests/Client/; data/text/; tasks/E31-net-menu/f-debug-control/
assignee: claude
owner:
needs:
---

# E31.f Debug room: control for everybody

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
In the debug room the player decides for every participant (GROUP.md answer): the draft for both captains, both teams and kits
in team select and the locker room, Готов for all. The bots never act on their own in the lobby. Before the match a panel in
the lobby changes each bot's ping, jitter and loss (applied at once through `LagTransport.Set`).

## Approach (to confirm while working)
The lobby screen draws and sends for one client at a time: in the debug room a key (Select / Tab) switches the controlled
participant between the player and the bots (a line «Управление: kato_b»); the lobby requests go out from that bot's
`NetClient`. Readiness steps that only wait for the others (non-captains' Готов) are done for the bots automatically when the
player readies. No server change: the server sees ordinary clients.

## Steps
1. `NetSession`: the controlled client (`Acting`), the switch; `LobbyScreen` uses it for what it shows and sends.
2. The lag panel in the lobby (debug room only).
3. Smoke: the debug smoke drafts both sides from the player's pad (switching to the other captain) and starts the match.

## Done when
- [ ] The player alone takes a debug room from the draft to the match; bot lag editable in the lobby.
- [ ] `NOTES.md` written; `status: done`.
