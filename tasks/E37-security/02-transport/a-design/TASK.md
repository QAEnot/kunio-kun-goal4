---
id: E37.2.a
title: Select a protected transport for direct play and plan compatibility tests
status: todo
estimate: 55m
depends: E37.a
scope: tasks/E37-security/02-transport/
owner:
assignee: claude
needs:
---

# E37.2.a Select a protected transport for direct play and plan compatibility tests

## Goal
Recommend a maintained secure transport and create implementation cards for direct play.

## Context
Room authentication and protection of subsequent packets are separate requirements. Direct connections currently use LiteNetLib. The relay has its own protocol.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `docs/NETPLAY.md` §§2–4 and 10, `src/Game.Net/Transport/ITransport.cs` and `LiteNetTransport.cs`.
- `src/Game.Net/Auth/ServerHandshake.cs`, `src/Game.Server/HostCommand.cs` and `godot/Scripts/Net/NetSession.cs`.

## Steps
1. Map flows requiring confidentiality, sender authentication and replay protection, including reconnects, spectators and file transfers.
2. Compare supported libraries for Windows clients and Windows/Linux servers. Check distribution, licensing, server identity, compatibility with existing channels, packet sizes, latency and upgrade behaviour.
3. Specify how older peers are handled without silently losing protection. Preserve dedicated and listen hosting. Flag user-visible choices for the developer.
4. Add E37.2.b onward using `tasks/TEMPLATE.md` for an isolated prototype, integration, version compatibility and local interoperability tests. Include latency and loss comparisons against the current transport.

## Do not
Do not design custom cryptography, change the live protocol or change Mednafen.

## Verify
```
python scripts/task.py test Game.Net.Tests "LiteNetTransportTests|HandshakeTests"
python scripts/tasks.py --check
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] The recommendation lists tradeoffs, supported platforms and pending decisions.
- [ ] Scoped follow-ups include a successful protected session, rejected unauthenticated traffic and reconnect coverage.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
