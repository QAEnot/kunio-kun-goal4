---
id: E30.b
title: "Protocol 8: frozen handshake floor, extension tails, update and spectator messages"
status: done
estimate: 60m
depends: E30.a
scope: src/Game.Net/Messages/; src/Game.Net/Auth/; src/Game.Net/Server/ServerOptions.cs; src/Game.Server/HostOptions.cs; src/Game.Server/Admin/LiveConfig.cs; src/Game.Core/SimulationVersion.cs; tests/Game.Net.Tests/; tests/Game.Core.Tests/; docs/NETPLAY.md; docs/UPDATES.md; docs/DECISIONS.md; tasks/E30-updates-spectators/
owner:
needs:
---

# E30.b Protocol 8: frozen handshake floor, extension tails, update and spectator messages

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The codec speaks protocol 8: frozen messages end with an extension tail, Hello carries the simulation version, role wish and platform, the new messages UpdateOffer/UpdateChoice/PackageRequest/PackageChunk/RoomInfo exist, Players has the spectator bit and ids 1..64.

## Context
docs/UPDATES.md §1, §2, §4, §5 (the layouts). Protocol 7 is E29.i (ServerNotice).

## Read first
- `src/Game.Net/Messages/HandshakeMessages.cs`, `MessageCodec`, `MessageType.cs`.
- docs/UPDATES.md §1-§5; docs/NETPLAY.md §3, §10.

## Steps
1. `Hello.CurrentProtocol = 8`; an `ExtensionTail` reader/writer (B id, U16 length, bytes; ascending unique ids; unknown skipped; known with wrong length malformed) on Hello, Challenge, Auth, Welcome, Reject, Leave, ServerNotice and the new messages.
2. Hello tail fields 1 simulation version, 2 role wish, 3 platform; new types UpdateOffer, UpdateChoice, PackageRequest, PackageChunk (≤ 4096), RoomInfo (tail only, record version first) in a reserved range never reused.
3. Players: flag bit 4 spectator, count ≤ 64; LobbyRequest actions 11 «to spectators», 12 «to the list».
4. `Kunio.Game.Core.SimulationVersion.Current = 1` and a golden test: a fixed input stream through `ClassicMatch` gives a fixed hash, asserted with the version (a change of results fails until both are bumped).
5. Round-trip and malformed tests for every new or extended message; NETPLAY.md §3 rows, §4 order (UpdateOffer after Welcome), §10 spectators; a line "frozen floor" with the list.

## Do not
- Do not edit files outside `scope:`.
- No server or client behaviour (E30.c, E30.g).

## Verify
`python scripts/task.py test Game.Net.Tests "MessageCodec"` and `python scripts/task.py test Game.Core.Tests "SimulationVersion"`; expected: all pass.

## Done when
- [x] The goal holds; tests pass.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.b: …`.
