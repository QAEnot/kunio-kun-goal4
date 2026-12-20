---
id: E37.1.d
title: Exercise signed and rejected updates across local release flows
status: done
estimate: 50m
depends: E37.1.c
scope: tasks/E37-security/01-updates/d-integration/; tests/Game.Net.Tests/Update/; tests/Game.Server.Tests/UpdateReleaseTests.cs; godot/Scripts/Net/UpdateReleaseSmoke.cs; scripts/Test-UpdateRelease.ps1; docs/UPDATES.md
owner:
assignee: codex
needs:
---

# E37.1.d Exercise signed and rejected updates across local release flows

## Goal
Demonstrate the update boundary with local integration checks.

## Context
Existing smoke tests package local builds.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `tests/Game.Net.Tests/Update/UpdateSmokeTests.cs` and `godot/Scripts/Net/UpdateReleaseSmoke.cs`.

## Steps
1. Exercise a signed fixture, decline and a wrong publisher.
2. Verify standalone release behaviour and record platform limitations.

## Do not
Use disposable keys only.

## Verify
```
python scripts/task.py test Game.Net.Tests "UpdateSmokeTests|UpdateTransferTests"
python scripts/task.py test Game.Server.Tests "UpdateReleaseTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [x] Integration evidence covers successful and rejected downloads.
- [x] Record evidence, open questions and verification in `NOTES.md`.
