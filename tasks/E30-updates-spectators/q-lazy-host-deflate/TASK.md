---
id: E30.q
title: "Listen server: deflate the own install only when hosting, offer it when ready"
status: done
estimate: 45m
depends: E30.h
scope: godot/Scripts/Net/NetSession.cs; godot/Scripts/Net/OwnInstall.cs; docs/UPDATES.md; src/Game.Net/Server/; tests/Game.Net.Tests/Server/; tasks/E30-updates-spectators/q-lazy-host-deflate/
owner:
needs:
---

# E30.q Listen server: deflate the own install only when hosting, offer it when ready

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A player who only joins never deflates the ~190 MB install; the host starts preparing it when the room is created, and
clients that arrived before it was ready get the UpdateOffer as soon as it is.

## Context
`NetSession` starts `OwnInstall.Store` on a background task when the netplay menu opens, for everyone (E30.h NOTES.md);
a room hosted before it finishes offers nothing (logged). The cost on a release was not measured.

## Read first
- `godot/Scripts/Net/NetSession.cs` (`s_ownStore`, `StartHost`), `OwnInstall.cs`; `docs/UPDATES.md` §4 (listen server).
- `src/Game.Net/Server/ServerCore.cs`: where the offer is sent (`ServerOptions.Updates`).

## Steps
1. Start the deflate in `StartHost` (not on menu open); dispose it with the host.
2. Let the server take its store later (e.g. `ServerCore.SetUpdates(UpdateStore)` on the server thread): offer to every
   connected peer that would have been offered at its handshake and has not answered yet; new peers as now.
3. Measure the deflate time of a release install and log it once.
4. Tests in `tests/Game.Net.Tests/Server/`: `LateUpdateStoreIsOfferedToWaitingPeers`, `LateUpdateStoreSkipsPeersThatChose`.
5. Update `docs/UPDATES.md` §4 (listen server paragraph) — add `docs/UPDATES.md` to scope when taking the card.

## Do not
- Do not edit files outside `scope:`; do not change the messages.

## Verify
`python scripts/task.py test Game.Net.Tests "LateUpdateStore|UpdateTransfer|UpdateSmoke"`; expected: all pass. Client build 0 errors.

## Done when
- [ ] Joining players do not deflate; a late store is offered.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E30.q: …`.
