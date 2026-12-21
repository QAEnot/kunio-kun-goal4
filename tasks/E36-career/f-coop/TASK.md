---
id: E36.f
title: Share captain saves and manage a cooperative squad
status: done
estimate: 60m
depends: E36.e
scope: tasks/E36-career/f-coop/; src/Game.Core/; src/Game.Net/; src/Game.Content/Statistics/; src/Game.Server/HostCommand.cs; godot/Scripts/Net/; godot/Scripts/Ui/Screens/; data/text/; tests/Game.Net.Tests/; docs/NETPLAY.md
owner:
assignee: codex
needs:
---

# E36.f Shared squad

## Goal
Play with the complete Japan squad, individual readiness, negotiated positions, portable saves and shared locker actions.

## Context
Developer approved the cooperative design following E36.e. Keep regular drafts and offline saves separate.

## Read first
E36 GROUP, E36.e NOTES, ClassicCareer, ClassicTeamStats, MatchStarter, Lobby, NetSession, CareerMeeting.

## Steps
1. Extend the authoritative campaign checkpoint, wire validation and setup of both halves.
2. Handle individual seats, consent, locker edits, captain handoff and recovery.
3. Build the pitch, menus and local archive. Test six peers and the Godot client.

## Do not
Do not commit private assets or trust uploaded rankings.

## Verify
Run python scripts/task.py test Game.Net.Tests "CoopCareer|LobbyTests|MessageCodec|FrozenFloor" and python scripts/task.py test Game.Core.Tests "ClassicCareer|MatchStarter" and scripts/Test-GodotClient.ps1.

## Done when
- [x] Verified server state, team management, backup, match and client flow.
- [x] Record evidence and limitations in NOTES.md.
