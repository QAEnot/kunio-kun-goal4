---
id: E37.1.c
title: Enforce publisher trust before staging, installation and client launch
status: todo
estimate: 60m
depends: E37.1.b
scope: tasks/E37-security/01-updates/c-verify/; src/Game.Update/; tests/Game.Update.Tests/; godot/Scripts/Boot/VersionLauncher.cs; godot/Scripts/Net/UpdateFlow.cs; godot/Scripts/Net/LobbyScreen.cs; data/text/; docs/UPDATES.md
owner:
assignee: codex
needs:
---

# E37.1.c Enforce publisher trust before staging, installation and client launch

## Goal
Apply verification through the client and updater.

## Context
An offer is untrusted until local checks pass.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Game.Update/InstallLayout.cs`, `UpdateInstaller.cs`, `UpdaterCommand.cs`, `VersionStart.cs`, `PackageDownloader.cs` and `godot/Scripts/Net/UpdateFlow.cs`.

## Steps
1. Reject unknown manifests before writing package files. Verify installed and staged candidates before execution, including redirect.
2. Explain refusal in both locales. Preserve decline and local play.
3. Add rejection and migration coverage alongside signed fixtures.

## Do not
Keep data mods and offline root launch independent.

## Verify
```
python scripts/task.py test Game.Update.Tests "PublisherTrustTests|PackageDownloaderTests|UpdaterTests|VersionStartTests"
python scripts/task.py test Game.Content.Tests "TextTests|FontTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] Unknown executable builds cannot be accepted by production update paths.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
