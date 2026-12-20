---
id: E37.e
title: Check server resource limits and cleanup with local tests
status: todo
estimate: 55m
depends: E37.a
scope: tasks/E37-security/e-limits/; tests/Game.Net.Tests/Server/ResourceLimitTests.cs; tests/Game.Net.Tests/Auth/HandshakeTests.cs
owner:
assignee: claude
needs:
---

# E37.e Check server resource limits and cleanup with local tests

## Goal
Document limits on pending connections and retained state, then test cleanup with a controlled clock.

## Context
A server limits authentication attempts and reserves disconnected slots for reconnects. Measure how state returns to its expected steady level during normal lifecycle changes.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Game.Net/Auth/AttemptLimiter.cs`, `ServerHandshake.cs`, `src/Game.Net/Server/ServerCore.cs` and `docs/NETPLAY.md` §§4 and 10.
- `tests/Game.Net.Tests/Auth/HandshakeTests.cs`, `tests/Game.Net.Tests/Server/ServerCoreTests.cs` and `tests/Game.Net.Tests/Simulation/NetplayStressTests.cs`.

## Steps
1. List documented caps, owners and expiry rules for pending handshakes, players, spectators, kept slots, transfers and queues. Separate unmeasured behaviour from confirmed bounds.
2. Use MemoryTransport and a controlled clock to cover admission at configured capacity, timeout, normal departure and reuse of a released slot. Confirm a current match keeps progressing.
3. Record actual counts and cleanup timings in NOTES. For missing safeguards add scoped follow-up cards under this folder and link their IDs in the release review handoff.

## Do not
No traffic to external systems, unbounded loads or invented production thresholds. Keep the simulation unchanged.

## Verify
```
python scripts/task.py test Game.Net.Tests "ResourceLimitTests|HandshakeTests|SpectatorTests"
python scripts/tasks.py --check
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] Each lifecycle case has a repeatable local check.
- [ ] The inventory distinguishes tested caps from open capacity questions.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
