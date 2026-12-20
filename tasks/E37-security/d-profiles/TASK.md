---
id: E37.d
title: Protect saved room keys and support forgetting them
status: todo
estimate: 60m
depends: E37.a
scope: tasks/E37-security/d-profiles/; src/Game.Net/Client/NetConfigs.cs; godot/Scripts/Net/JoinScreen.cs; godot/Scripts/Net/RoomKeyStore.cs; tests/Game.Net.Tests/Client/NetConfigsTests.cs; docs/MEDNAFEN.ru.md
owner:
assignee: claude
needs:
---

# E37.d Protect saved room keys and support forgetting them

## Goal
Allow players to keep connection profiles without leaving reusable keys in plain text.

## Context
Saved connection sections currently include a room key. Players may already have several stored profiles. The separate relay password is transient.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Game.Net/Client/NetConfigs.cs`, `godot/Scripts/Net/JoinScreen.cs` and `docs/MEDNAFEN.ru.md` under profiles.
- `tests/Game.Net.Tests/Client/NetConfigsTests.cs` and `godot/Kunio.Client.csproj`.

## Steps
1. Specify save, forget and migration behaviour for the old single profile and the current multi-profile format. Record any user-facing decision before changing the save contract.
2. Keep platform-specific storage in the client. Use an established OS credential store if remembering a key, otherwise prompt again. Handle unavailable storage and removed profiles without writing cleartext secrets.
3. Add profile round-trip, deletion, migration and unavailable-store tests with synthetic values. Verify that the relay password stays transient and document the behaviour.

## Do not
Do not put OS dependencies in Game.Net, print keys, modify real user profiles in tests or silently discard existing credentials.

## Verify
```
python scripts/task.py test Game.Net.Tests "NetConfigsTests|FieldPasteTests"
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] Newly saved profiles contain no plaintext keys.
- [ ] Migration, forgetting and storage failure have documented outcomes.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
