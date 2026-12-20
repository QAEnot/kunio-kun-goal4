---
id: E37.c.1
title: Remove retired name-based host options from deployment examples
status: todo
estimate: 15m
depends: E37.c
scope: tasks/E37-security/c-host/migration/; docs/NETPLAY.md; deploy/README.md; deploy/server.conf; deploy/Dockerfile; src/Game.Net/Lobby/Lobby.cs
owner:
assignee: codex
needs:
---

# E37.c.1 Remove retired name-based host options from deployment examples

## Goal
Keep documentation consistent with E37.c.

## Context
The options list is also copied to release archives.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `docs/ADMIN.md`, `deploy/server.conf` and `docs/NETPLAY.md` ?11.

## Steps
1. Remove stale switches and refer to authenticated assignment.
2. Document the DTLS cutover in deploy instructions.

## Do not
Keep active admin options.

## Verify
```
python scripts/tasks.py --check
git diff --check
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] All usage examples reflect the new policy.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
