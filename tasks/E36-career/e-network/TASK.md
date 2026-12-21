---
id: E36.e
title: Play a shared Japan season with six network players
status: done
estimate: 60m
depends: E36.d
scope: tasks/E36-career/e-network/; src/Game.Core/Flow/ClassicCareer.cs; src/Game.Net/; src/Game.Server/HostCommand.cs; tests/Game.Net.Tests/; godot/Scripts/Net/; godot/Scripts/Ui/Screens/DraftScreen.cs; data/text/; docs/NETPLAY.md
owner:
assignee: codex
needs:
---

# E36.e Network career

## Goal
Six peers play one Japan campaign against AI in the existing network room.

## Context
Developer request 2026-12-21. Use the classic qualification and cup with the network match and locker.

## Read first
E36.c NOTES, ClassicCareer, Lobby, ServerCore, LobbyScreen, DraftScreen.

## Steps
1. Add server-owned progress, checkpoint and versioned lobby exchange.
2. Connect one-sided drafting, result handling and the Godot lobby.
3. Test six participants, progression, restrictions and resume.

## Do not
Keep offline saves separate. No assets in git or client-supplied scores.

## Verify
Run python scripts/task.py test Game.Net.Tests "CoopCareer|LobbyTests|ServerCoreTests|FrozenFloor|MessageCodec"
and python scripts/task.py test Game.Core.Tests ClassicCareer, build the server and run scripts/Test-GodotClient.ps1.

## Done when
- [ ] Six people can take all positions and continue a shared season.
- [ ] Results are authoritative, tests pass and NOTES.md records limits.
