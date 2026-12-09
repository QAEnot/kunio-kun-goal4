---
id: E5.s
title: The host's match settings in the netplay room (mode, half time, bots, humidity, view, super shots)
status: done
estimate: 60m
depends: E5.r, E24.c
scope: godot/Scripts/Net/; godot/Scripts/Ui/Screens/; data/text/; src/Game.Net/; tests/Game.Net.Tests/; docs/NETPLAY.md; tasks/E5-netplay/s-room-settings/
owner:
assignee: claude
needs: 
---

# E5.s The host's match settings in the netplay room

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E5-netplay/` context.

## Goal
In the Room phase (the draft) the host opens a match settings screen in the game's UI kit and changes the room's
`MatchConfig`: mode (minibattle +penalties +overtime, PK tournament, PK training), half time, bot speed, humidity,
view rule (Wide / Classic) and super shots (original / hack). Start sends `MenuEdit Settings`; every client sees the
new settings.

## Context
The developer (2026-12-09, VDS test): the room always plays the default config; no client sends `MenuEditKind.Settings`
(the server's `Lobby.ApplyEdit` already accepts it from the host in the Room phase).

## Steps
1. `RoomSettingsScreen` (UiScreen): rows over the room's config; `ToConfig()`.
2. `NetRoomSettingsView`: shown over the lobby on the host's button «Настройки матча» in the Room phase; Start sends
   the edit, B goes back to the draft.
3. Room info shows the settings; texts ru/en; netplay smoke opens the screen, changes the half time and checks that the
   lobby's config follows; screenshot.

## Do not
- Weather (rain, wind, surface, lightning, tornado) stays at the defaults: a later card if wanted.

## Done when
- [ ] The host changes the settings in the room; the match uses them; smoke and tests pass.
- [ ] `NOTES.md` written.
- [ ] `status: done`, owner cleared, committed with `E5.s: …`.
