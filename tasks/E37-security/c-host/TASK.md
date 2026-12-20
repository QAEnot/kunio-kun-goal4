---
id: E37.c
title: Separate lobby host assignment from display names
status: todo
estimate: 55m
depends: E37.a
scope: tasks/E37-security/c-host/; src/Game.Net/Server/ServerCore.cs; src/Game.Net/Server/ServerOptions.cs; src/Game.Server/HostOptions.cs; src/Game.Server/HostCommand.cs; tests/Game.Net.Tests/Server/DedicatedOptionsTests.cs; tests/Game.Net.Tests/Server/Admin/AdminPlayerActionTests.cs; docs/ADMIN.md
owner:
assignee: claude
needs:
---

# E37.c Separate lobby host assignment from display names

## Goal
Give operators a documented way to assign a host through authenticated administration without relying on a nickname.

## Context
The legacy `--admin` option grants lobby host by name. The existing admin API can already assign a host by player ID. This is separate from authentication to the panel.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Game.Net/Server/ServerCore.cs` join handling and `src/Game.Server/HostOptions.cs`.
- `src/Game.Server/Admin/AdminActions.cs`, `docs/ADMIN.md` §§5–6 and `tests/Game.Net.Tests/Server/DedicatedOptionsTests.cs`.

## Steps
1. Inventory the name-based setting in configuration and CLI help. Record a migration path using the existing authenticated host action.
2. Confirm the compatibility policy for existing server configs before changing their semantics. Implement the agreed deprecation or removal, with an explicit operator message for legacy configs.
3. Test identical names, an authenticated host change, default first-player selection and host departure. Update operator instructions.

## Do not
Do not grant HTTP privileges to a lobby role, log tokens or change ordinary captain selection.

## Verify
```
python scripts/task.py test Game.Net.Tests "DedicatedOptionsTests|AdminPlayerActionTests|ServerCoreTests"
python scripts/task.py test Game.Server.Tests "AdminHostTests|AdminActionTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] A matching display name alone cannot override the host under the new policy.
- [ ] Existing configs have a tested, documented migration path.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
