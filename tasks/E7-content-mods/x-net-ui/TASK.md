---
id: E7.x
title: Netplay UI: mod teams in the network team select and screens; smoke with a new team
status: done
estimate: 60m
depends: E7.m, E7.w
scope: godot/Scripts/Net/; godot/Scripts/Ui/; godot/Scripts/Boot/; tasks/E7-content-mods/x-net-ui/
owner:
assignee: claude
needs: rom
---

# E7.x Netplay UI: mod teams in the network team select and screens; smoke with a new team

Before you start: read `docs/NETPLAY.md` §3, §5, `docs/CONTENT_PACKS.md` §3.19-§3.20.

## Goal
The network team select lists the room's mod teams with their names; locker room, kit and tactics screens of a network match draw a mod team's art; a loopback smoke plays a mod team.

## Context
Follows E7.m (numbers in the lobby) and E7.w (transfer).

## Read first
- `src/Game.Net/Lobby/Lobby.cs`, `src/Game.Net/Messages/LobbyMessages.cs`, `src/Game.Server/HostCommand.cs`, `godot/Scripts/Net/NetSession.cs`.

## Steps
1. Net team select rows from the registry. 2. Net screens use the image team. 3. Smoke over loopback with a new team.

## Do not
- No ROM data or extracted assets in the repository or in test fixtures.

## Verify
```
python scripts/task.py test Game.Net.Tests "Lobby"
```

## Done when
- [x] Goal reached; tests pass; `NOTES.md` written.
