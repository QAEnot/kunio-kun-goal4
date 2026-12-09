---
id: E24.b
title: "Game.Net: the lobby's draft rules and the protocol 3 messages"
status: done
estimate: 60m
depends: E24.a
scope: src/Game.Net/; tests/Game.Net.Tests/; godot/Scripts/Net/LobbyScreen.cs; tasks/E24-lobby-draft/b-draft-server/
owner:
assignee: claude
needs: 
---

# E24.b Game.Net: the lobby's draft rules and the protocol 3 messages

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E24-lobby-draft/GROUP.md`.

## Goal
The server's `Lobby` runs the Room phase as the captains' draft of E24.a: captains, handover, turns, select / place /
move / return, ready per captain, reset by both captains; Room → Team select when both are ready, with `MatchConfig`
humans and line-up controllers from the placement. Protocol 3.

## Context
E24.a wrote the rules into docs/NETPLAY.md §5 and §3. The client screen is E24.c.

## Read first
- docs/NETPLAY.md §3, §5 (E24.a); E24.a NOTES.
- `src/Game.Net/Lobby/Lobby.cs`, `LobbyMessages.cs`, `src/Game.Net/Server/ServerCore.cs`.
- `tests/Game.Net.Tests/LobbyTests.cs`, `MessageCodecTests.cs`.

## Steps
1. Draft state in `Lobby`: list in join order, captains, positions, turn, selections, ready, reset request; the request
   handlers with their rights (only the own side's captain; turn only for a pick from the list).
2. Leaves and joins during the draft; captain succession.
3. LobbyState / LobbyRequest codecs (protocol 3), `CurrentProtocol = 3`; the old number actions removed.
4. Tests: handover, alternating picks, a full team, swap, return (gives one extra pick), ready cleared by a change, reset needs both, leave of a
   captain, the resulting `MatchConfig` humans and controllers; codec round trips and sizes.

## Do not
- Do not edit files outside `scope:` (the client builds on the old messages until E24.c: keep `NetSession` compiling by a
  thin adapter only if needed, and say so in NOTES).
- Do not change Team select, Tactics or Match rules.

## Verify
```
python scripts/task.py test Game.Net.Tests "Lobby|MessageCodec|ServerCore"
```
Expected: all pass.

## Done when
- [x] The draft runs on the server as in NETPLAY.md §5; tests listed above pass.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E24.b: …`.
