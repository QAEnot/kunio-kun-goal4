---
id: E37.f.1
title: Verify Windows key protection and track the generated client UID
status: done
estimate: 15m
depends: E37.d
scope: tasks/E37-security/f-review/windows/; godot/Scripts/Net/RoomKeyStore.cs.uid; tests/Game.Net.Tests/Game.Net.Tests.csproj; tests/Game.Net.Tests/Client/RoomKeyStoreTests.cs
owner:
assignee: codex
needs:
---

# E37.f.1 Verify Windows key protection and track the generated client UID

## Goal
Keep the client key protection smoke repeatable.

## Context
The Godot import assigned an ID to the new script. Unit tests can link its standalone OS adapter without engine dependencies.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `godot/Scripts/Net/RoomKeyStore.cs`, `tests/Game.Net.Tests/Client/NetConfigsTests.cs`.

## Steps
1. Retain the generated UID. Link the production adapter into the test project only.
2. Check a disposable Unicode value, corrupted ciphertext and unsupported platforms.

## Do not
Keep credentials in memory. Do not open user profiles.

## Verify
```
python scripts/task.py test Game.Net.Tests "RoomKeyStoreTests|NetConfigsTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [x] The Windows adapter round-trips a fresh key and rejects tampering.
- [x] Record evidence, open questions and verification in `NOTES.md`.
