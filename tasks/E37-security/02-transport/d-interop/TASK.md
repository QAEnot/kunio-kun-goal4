---
id: E37.2.d
title: Measure direct transport delivery under latency and packet loss
status: todo
estimate: 40m
depends: E37.2.c
scope: tasks/E37-security/02-transport/d-interop/; tests/Game.Net.Tests/Transport/DirectDeliveryTests.cs; docs/NETPLAY.md
owner:
assignee: codex
needs:
---

# E37.2.d Measure direct transport delivery under latency and packet loss

## Goal
Exercise local loopback and compare reliable delivery and latency under controlled conditions.

## Context
DTLS changes packet sizes and connection time.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `tests/Game.Net.Tests/Transport/LiteNetTransportTests.cs` and `src/Game.Net/Transport/DtlsLayer.cs`.

## Steps
1. Use deterministic local delay and loss. Measure a plain library baseline only in tests.
2. Check large and small messages across channels. Record limitations.

## Do not
Use no public network traffic.

## Verify
```
python scripts/task.py test Game.Net.Tests "DirectDeliveryTests|DtlsTests|LiteNetTransportTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] Measurements and platform coverage are recorded.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
