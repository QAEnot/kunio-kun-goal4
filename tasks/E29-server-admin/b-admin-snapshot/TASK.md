---
id: E29.b
title: "Game.Net: admin snapshot of a room"
status: done
estimate: 60m
depends: E29.a
scope: src/Game.Net/Server/Admin/; src/Game.Net/Server/ServerCore.cs; src/Game.Net/Transport/; src/Game.Net/Simulation/INetMatch.cs; src/Game.Net/Simulation/ClassicNetMatch.cs; tests/Game.Net.Tests/Server/Admin/; tasks/E29-server-admin/b-admin-snapshot/
owner:
assignee: claude
needs:
---

# E29.b Admin snapshot

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
`ServerCore.AdminSnapshot()` returns an immutable `Kunio.Game.Net.Server.Admin.RoomSnapshot` with everything docs/ADMIN.md lists
for status, players and match, built on the loop thread.

## Context
The HTTP host (E29.e) publishes it to readers on other threads; the panel (E29.g) and CLI (E29.j) show it.

## Read first
- `docs/ADMIN.md` (snapshot fields); `ServerCore.cs` (Lobby, Sessions, HealthOf, LateInputs, Resyncs); `PlayerSessions.cs`;
  `ITransport.cs`, `LiteNetTransport.cs`, `MemoryTransport.cs`.

## Steps
1. `RoomSnapshot` (room id/name, phase, revision, host, config summary, series, match step, kept slots with time left, counters)
   and `PlayerSnapshot` (id, name, IP, joined, human number, side/position, captain, host, health, waiting-to-join, pack match).
2. RTT: add `int RoundTripMs(int peer)` to `ITransport` (-1 unknown): LiteNet's peer ping, MemoryTransport its simulated latency.
3. Match clock and score: only from RAM addresses already documented in Game.Core (find the existing reader or constant; no new
   address without evidence). Expose them through `INetMatch` if needed; if a value has no documented address, leave it out and
   write it under Handoff.
4. Tests (`tests/Game.Net.Tests/Server/Admin/`): an in-memory server with two clients through the draft to a match; the snapshot
   shows names, numbers, captain, host, phase, step advancing; a dropped client shows health 3 and a kept slot.

## Do not
- Do not make ServerCore thread-safe or touch it from another thread.
- Do not change the protocol.

## Verify
`python scripts/task.py test Game.Net.Tests "RoomSnapshot"` plus the existing `ServerCore|Lobby` filters.

## Done when
- [ ] Snapshot and tests pass; `NOTES.md` (fields, RAM addresses used with their source); committed with `E29.b: …`.
