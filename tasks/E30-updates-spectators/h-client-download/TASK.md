---
id: E30.h
title: "Client: offer dialog, download with progress, verification, staging"
status: done
estimate: 60m
depends: E30.g, E30.d
scope: godot/Scripts/Net/; godot/Scripts/Ui/; godot/Kunio.Client.csproj; src/Game.Update/; tests/Game.Update.Tests/; src/Game.Net/Client/NetClient.cs; src/Game.Net/Server/ServerCore.cs; tests/Game.Net.Tests/Server/SpectatorTests.cs; data/text/; docs/UPDATES.md; tasks/E30-updates-spectators/h-client-download/
owner:
needs:
---

# E30.h Client: offer dialog, download with progress, verification, staging

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The client shows the offer (components with sizes, each ticked by the player), takes the files it already has by SHA-256, downloads the rest (64 requests in flight, resumable) into `versions/<v>/.staging/`, verifies every file and offers «Перезапустить в версии X» or watches.

## Context
docs/UPDATES.md §3, §4, §7. Decline = spectator.

## Read first
- `Kunio.Game.Update.PackageManifest` (E30.f), the mod download client (E7.w), the waiting screen loader (E30.e).

## Steps
1. Engine-free `PackageDownloader` in Game.Update (plan from the manifest and local files by hash, requests window, resume, verify) + tests with an in-memory transport.
2. The dialog (RU/EN), the progress on the ball loader, decline → spectator.
3. A version already installed in `versions/` is offered as «Запустить версию X» without a download.

## Do not
- Do not edit files outside `scope:`.

## Verify
`python scripts/task.py test Game.Update.Tests "PackageDownloader"`; expected: all pass.

## Done when
- [x] The goal holds; tests pass.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.h: …`.
