---
id: E34.a
title: Experimental native netplay via Mednafen-Server in the network menu
status: done
estimate: 60m
depends: E31, E30
scope: src/Game.Net/Transport/; src/Game.Net/Server/ServerThread.cs; src/Game.Net/Client/NetConfigs.cs; src/Game.Net/Client/FieldPaste.cs; godot/Scripts/Net/; godot/Scripts/Ui/Screens/JoinMenuScreen.cs; data/text/; tests/Game.Net.Tests/; docs/MEDNAFEN.ru.md; tasks/E34-mednafen/
assignee: codex
owner:
needs:
---

# E34.a Experimental Mednafen rooms

## Goal
Host and join native games via Mednafen from the existing localized pixel menu.

## Context
The developer requested the previously tested relay approach with native styling. Mednafen broadcasts
all state messages. Protect individual sessions and retain the authority and rollback.

## Read first
- docs/NETPLAY.md, src/Game.Net/Transport/ITransport.cs, godot/Scripts/Net/NetSession.cs
- godot/Scripts/Ui/Screens/JoinMenuScreen.cs, the upstream 0.5.2 server source

## Steps
1. Add a bounded protocol 3 adapter with protected per-peer traffic and in-client hosting.
2. Add a persisted connection choice and localized room feedback to the network screens.
3. Test framing, isolation, lobby and match play, document usage and limits.

## Do not
- Do not change simulation, default UDP behavior or contact public servers.

## Verify
- `python scripts/task.py test Game.Net.Tests "Mednafen|NetConfigs|FieldPaste|ServerThread"`
- Run local Mednafen-Server interoperability checks and Godot smoke.

## Done when
- [ ] Native host and guests can play through a local relay.
- [ ] Saved profiles, menu, tests and notes are complete.
