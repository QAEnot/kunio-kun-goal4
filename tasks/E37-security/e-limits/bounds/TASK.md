---
id: E37.e.1
title: Bound retained authentication state and pending admin commands
status: done
estimate: 55m
depends: E37.e
scope: tasks/E37-security/e-limits/bounds/; src/Game.Net/Auth/AttemptLimiter.cs; src/Game.Net/Auth/ServerHandshake.cs; src/Game.Net/Transport/DtlsLayer.cs; src/Game.Server/Admin/AdminQueue.cs; tests/Game.Net.Tests/Auth/HandshakeTests.cs; tests/Game.Server.Tests/Admin/AdminHostTests.cs; docs/ADMIN.md
owner:
assignee: codex
needs:
---

# E37.e.1 Bound retained authentication state and pending admin commands

## Goal
Give authentication bookkeeping and the admin queue explicit retention limits.

## Context
The limiter drops stale timestamps only when a specific address returns. The command queue can outlive HTTP requests.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Game.Net/Auth/AttemptLimiter.cs`, `src/Game.Net/Auth/ServerHandshake.cs`, `src/Game.Server/Admin/AdminQueue.cs` and `src/Game.Server/Admin/AdminHost.cs`.

## Steps
1. Expire one-off addresses across the sliding window and cap retained entries using the existing refusal cache budget.
2. Use existing peer and HTTP limits to bound pending authentication and admin requests. Preserve active sessions and return explicit backpressure.
3. Test controlled expiry, concurrent admission, saturation and recovery.

## Do not
Do not change match capacity, timeout semantics of accepted admin actions or the established rate limits.

## Verify
```
python scripts/task.py test Game.Net.Tests "ResourceLimitTests|HandshakeTests|DtlsTests|LiteNetTransportTests"
python scripts/task.py test Game.Server.Tests "AdminHostTests|AdminActionTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [x] Tests cover saturation and recovery with no loss of existing active state.
- [x] Record evidence, open questions and verification in `NOTES.md`.
