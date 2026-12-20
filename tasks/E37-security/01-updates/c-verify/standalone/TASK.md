---
id: E37.1.c.1
title: Recheck the signed client entry in the standalone updater
status: todo
estimate: 25m
depends: E37.1.c
scope: tasks/E37-security/01-updates/c-verify/standalone/; src/Kunio.Updater/Program.cs; tests/Game.Update.Tests/UpdaterTests.cs
owner:
assignee: codex
needs:
---

# E37.1.c.1 Recheck the signed client entry in the standalone updater

## Goal
Check the executable selected by the standalone process before spawning.

## Context
An installed target may already exist when installation is skipped.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Kunio.Updater/Program.cs` and `src/Game.Update/InstallLayout.cs`.

## Steps
1. Bind the requested path to the signed client entry of the target version.
2. Test rejection and a successful child process.

## Do not
Do not rely only on a caller check.

## Verify
```
python scripts/task.py test Game.Update.Tests "UpdaterTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] The updater launches only a verified target entry.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
