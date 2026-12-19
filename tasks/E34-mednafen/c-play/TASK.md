---
id: E34.c
title: Single Mednafen play action and listen host succession
status: done
estimate: 60m
depends: E34.b
scope: src/Game.Net/; godot/Scripts/Net/; godot/Scripts/Ui/Screens/JoinMenuScreen.cs; data/text/; tests/Game.Net.Tests/; docs/MEDNAFEN.ru.md; tasks/E34-mednafen/c-play/
assignee: codex
owner:
needs:
---

# E34.c Automatic Mednafen rooms

## Goal
One Play action for each player, with a successor to the listen authority.

## Context
The developer requested the familiar emulator workflow and continuation after host loss.

## Read first
- E34.b notes and docs/MEDNAFEN.ru.md
- MednafenTransport, ServerCore, NetClient, JoinMenuScreen and NetSession

## Steps
1. Join first, create only on an empty room, resolve concurrent starts.
2. Advertise a successor and transfer authority at the confirmed simulation edge.
3. Exercise real loopback clients, reconnect, spectator and UDP regression.

## Do not
- Keep load tests on loopback. Limit live verification to the developer's requested server and key. Never share private reconnect tokens.

## Verify
- Mednafen, handshake, lobby, client and rollback tests plus Godot smoke.

## Done when
- [x] Players can start together and continue after the listen host leaves.
