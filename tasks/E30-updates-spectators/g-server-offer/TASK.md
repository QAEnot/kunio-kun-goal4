---
id: E30.g
title: "Server: --update <dir>, UpdateOffer and package transfer"
status: done
estimate: 60m
depends: E30.c, E30.f
scope: src/Game.Net/Server/; src/Game.Net/Update/; src/Game.Net/Auth/; src/Game.Net/Transport/; src/Game.Net/Messages/Message.cs; src/Game.Server/; tests/Game.Net.Tests/; tests/Game.Server.Tests/; docs/NETPLAY.md; docs/UPDATES.md; deploy/README.md; deploy/server.conf; tasks/E30-updates-spectators/g-server-offer/
owner:
needs:
---

# E30.g Server: --update <dir>, UpdateOffer and package transfer

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A client that cannot play gets UpdateOffer after Welcome with the packages the server holds (`--update <dir>` on the dedicated server, its own install on a listen server); PackageRequest is answered with deflated PackageChunks under a rate limit.

## Context
docs/UPDATES.md §2, §4.

## Read first
- `ModTransfer.cs` (the same pattern), `ServerHandshake`, `ServerOptions`; docs/UPDATES.md §4.

## Steps
1. Load the manifests from the dir, deflate each file once (cache in memory or a temp dir), offer the components for the client's platform.
2. UpdateChoice 0 → the client stays a spectator (full or info, §1).
3. PackageRequest → PackageChunk; `--update-rate` (default 4 MB/s, listen 1 MB/s), a quarter during a match; a separate channel.
4. Tests: offer contents, chunks reassemble to the SHA-256, the rate limit.

## Do not
- Do not edit files outside `scope:`.

## Verify
`python scripts/task.py test Game.Net.Tests "UpdateTransfer"`; expected: all pass.

## Done when
- [x] The goal holds; tests pass.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.g: …`.
