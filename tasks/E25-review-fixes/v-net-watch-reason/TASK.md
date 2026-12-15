---
id: E25.v
title: Show why a player only watches (other game pack), reset an emptied room at the result, keep the smoke's log apart
status: done
estimate: 90m
depends: E25.u
scope: godot/Scripts/Net/; godot/Scripts/Ui/Screens/DraftScreen.cs; data/text/; src/Game.Net/Lobby/; src/Game.Net/Server/ServerCore.cs; tests/Game.Net.Tests/; scripts/Test-GodotClient.ps1; docs/NETPLAY.md; tasks/E25-review-fixes/v-net-watch-reason/
owner:
assignee: claude
needs:
---

# E25.v Show why a player only watches

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A player whose gameplay hash differs from the room's sees, on the draft itself, that they only watch and why (both hashes); a
captain sees why a grey player cannot be picked (developer's report 2026-12-15: a grey name, no captaincy, could not be picked).

## Context
- Grey in the draft = `PlayerEntry.Matches` false = the hash in PeerInfo is not the room's (`Lobby.Matches`); the only hint was a
  line on the room info screen.
- A client booted from the ROM (no pack) has an empty gameplay hash; PeerInfo needs 32 bytes.
- A room whose players all leave at the result stays in Result until somebody joins and the host presses "next game".
- The smoke runs in the developer's user folder: its `godot.log` pushed the developer's game logs out of Godot's last 5.

## Steps
1. DraftScreen: status "you watch: other pack" and a hint with the own and the room's hash; a captain's cursor on a grey player
   says why. Strings RU/EN.
2. JoinScreen: no network game without a content pack (message).
3. Lobby: the last player leaving at the result returns the room to the Room with a new series; test.
4. ServerCore logs a PeerInfo whose hash differs; `Test-GodotClient.ps1` writes Godot's log to a temp file.

## Do not
- Do not change the protocol or the hash rule.

## Verify
`python scripts/task.py test Game.Net.Tests "LobbyTests|ServerCoreTests"`; client build.

## Done when
- [ ] Reason visible on the draft; ROM boot refused for netplay; emptied result room resets; smoke log apart; `NOTES.md`.
