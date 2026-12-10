---
id: E7.m
title: Netplay: mod teams in the room and the match (registry numbers, Start, records on server and client)
status: done
estimate: 60m
depends: E7.j, E7.o
scope: src/Game.Net/; src/Game.Content/Teams/; src/Game.Server/; godot/Scripts/Net/; tests/Game.Net.Tests/; docs/NETPLAY.md; tasks/E7-content-mods/m-net-teams/
owner:
assignee: claude
needs: rom
---

# E7.m Netplay: mod teams in the room and the match (registry numbers, Start, records on server and client)

Before you start: read `docs/NETPLAY.md` §3, §5, `docs/CONTENT_PACKS.md` §3.19-§3.20.

## Goal
A room offers every team of the server's registry (classic and mod teams, numbered as the registry); a captain may pick a mod team; LobbyState and Start carry each side's mod team; the server and every client build the same per-side team records, so the start hashes agree.

## Context
Clients with the server's gameplay hash have the same registry (the hash covers the mod teams in order), so a registry number names the same team everywhere. Protocol 4.

## Read first
- `src/Game.Net/Lobby/Lobby.cs`, `src/Game.Net/Messages/LobbyMessages.cs`, `src/Game.Server/HostCommand.cs`, `godot/Scripts/Net/NetSession.cs`.

## Steps
1. Lobby: team looks by registry number, TeamPick past 14, mod picks per side. 2. LobbyState/Start: 2 bytes of mod picks. 3. ClassicNetMatch.Create with records; the factory takes the mod picks. 4. Server and client build records from the registry. 5. NETPLAY.md.

## Do not
- No ROM data or extracted assets in the repository or in test fixtures.

## Verify
```
python scripts/task.py test Game.Net.Tests "Lobby|Messages|NetMatch"
```

## Done when
- [x] Goal reached; tests pass; `NOTES.md` written.
