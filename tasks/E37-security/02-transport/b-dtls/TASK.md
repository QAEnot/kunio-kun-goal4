---
id: E37.2.b
title: Wrap UDP datagrams with maintained DTLS and test local sessions
status: todo
estimate: 60m
depends: E37.2.a
scope: tasks/E37-security/02-transport/b-dtls/; src/Game.Net/Game.Net.csproj; src/Game.Net/Transport/DtlsLayer.cs; src/Game.Net/Auth/RoomKey.cs; tests/Game.Net.Tests/Transport/DtlsTests.cs; src/Game.Net/Properties/AssemblyInfo.cs
owner:
assignee: codex
needs:
---

# E37.2.b Wrap UDP datagrams with maintained DTLS and test local sessions

## Goal
Build an isolated LiteNetLib packet layer backed by Bouncy Castle DTLS.

## Context
See E37.2.a for constraints.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Game.Net/Transport/LiteNetTransport.cs`, `src/Game.Net/Auth/RoomKey.cs` and Bouncy Castle DTLS APIs.

## Steps
1. Use an authenticated PSK suite with cookie verification, bounded handshake resources and timeouts.
2. Test loopback delivery, replay rejection and incorrect keys with local fixtures.

## Do not
No raw game data on handshake failure.

## Verify
```
python scripts/task.py test Game.Net.Tests "DtlsTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] Sessions work in both directions. Failed sessions deliver no data.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
