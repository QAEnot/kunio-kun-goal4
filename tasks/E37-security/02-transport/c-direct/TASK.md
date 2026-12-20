---
id: E37.2.c
title: Require protected direct sessions on all game endpoints
status: todo
estimate: 60m
depends: E37.2.b
scope: tasks/E37-security/02-transport/c-direct/; src/Game.Net/Transport/; src/Game.Net/Server/ServerThread.cs; src/Game.Server/HostCommand.cs; src/Game.Server/ProbeCommand.cs; godot/Scripts/Net/; tests/Game.Net.Tests/Transport/; tests/Game.Net.Tests/Server/LateUpdateStoreTests.cs; tests/Game.Server.Tests/Admin/AdminSmokeTests.cs; docs/NETPLAY.md; docs/DEPLOY.md
owner:
assignee: codex
needs:
---

# E37.2.c Require protected direct sessions on all game endpoints

## Goal
Integrate DTLS into listen hosts, dedicated servers, probes and clients.

## Context
Protect all channels while preserving the original gameplay messages.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Game.Net/Transport/LiteNetTransport.cs`, `src/Game.Server/HostCommand.cs` and `godot/Scripts/Net/NetSession.cs`.

## Steps
1. Require a room key at direct factories. Handle rotation on new sessions.
2. Verify all channels and refuse legacy plaintext. Document migration and test the Godot build.

## Do not
No downgrade. Keep the relay path independent.

## Verify
```
python scripts/task.py test Game.Net.Tests "DtlsTests|LiteNetTransportTests|LateUpdateStoreTests|HandshakeTests"
python scripts/task.py test Game.Server.Tests "AdminSmokeTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] The direct factories require protection and old clients cannot negotiate plaintext.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
