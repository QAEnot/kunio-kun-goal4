---
id: E37.b
title: Keep player addresses private and test nickname limits
status: todo
estimate: 45m
depends: E37.a
scope: tasks/E37-security/b-privacy/; tests/Game.Net.Tests/Server/PlayerPrivacyTests.cs; tests/Game.Net.Tests/Client/FieldPasteTests.cs; docs/NETPLAY.md
owner:
assignee: claude
needs:
---

# E37.b Keep player addresses private and test nickname limits

## Goal
Protect the player list and room information contract with regression tests and document who sees an address.

## Context
Existing clipboard and message tests cover string limits. Add explicit checks for a player joining and for public views seen by players and spectators.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Game.Net/Client/FieldPaste.cs`, `src/Game.Net/Messages/Wire.cs`, `HandshakeMessages.cs`, `LobbyMessages.cs` and `RoomInfoRecord.cs`.
- `tests/Game.Net.Tests/Server/ServerCoreTests.cs`, `RoomInfoTests.cs` and `tests/Game.Net.Tests/Client/FieldPasteTests.cs`.

## Steps
1. Cover a 32-byte name and over-limit text at the field and Hello boundaries, including a long string of binary digits, multibyte text and invalid UTF-8 at decoding. Use existing coverage where possible.
2. Use synthetic endpoints and distinct names. Assert the exact public fields in Players and RoomInfo for a participant and spectator. Check the private server view separately.
3. Document direct hosting, dedicated servers and relay visibility in `docs/NETPLAY.md`, including the distinction between the dedicated admin view and the lobby.

## Do not
Use local fixtures only. Do not promise anonymity from the actual network endpoint or change the protocol.

## Verify
```
python scripts/task.py test Game.Net.Tests "PlayerPrivacyTests|FieldPasteTests|MessageCodecTests|RoomInfoTests|RoomSnapshotTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] Tests cover both the accepted boundary and rejected names.
- [ ] Public views and the separate server view are verified and documented.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
