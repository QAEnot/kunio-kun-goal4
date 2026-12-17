---
id: E30.r
title: "Update dialog: show what will really be downloaded, not the whole packages"
status: in-progress
estimate: 60m
depends: E30.m, E30.n, E30.p
scope: src/Game.Update/; godot/Scripts/Net/UpdateFlow.cs; godot/Scripts/Net/UpdateReleaseSmoke.cs; godot/Scripts/Net/LobbyScreen.cs; tests/Game.Update.Tests/; data/text/; docs/UPDATES.md; tasks/E30-updates-spectators/r-real-size/
owner: claude
needs:
---

# E30.r Update dialog: show what will really be downloaded, not the whole packages

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The offer dialog shows the approximate size that will travel for the ticked components (files found on disk and equal files of two
packages counted once at most), not the whole packages' size (152.7 MB shown, 46.4 MB travelled in E30.p's run).

## Context
Developer's decision 2026-12-17: show the real size; `server-*` stays ticked by default. The offer holds only each package's deflated
size and its manifest's SHA-256; per-file deflated sizes are not sent, so the number is an estimate (raw size of the missing files ×
their package's deflate ratio), shown with «≈». The manifests must be fetched before the choice: the server answers PackageRequest
for any package of the offer without an UpdateChoice (docs/UPDATES.md §4).

## Read first
- `src/Game.Update/PackageDownloader.cs` (`TakeManifest`, `TryLocal`, parts), `InstallLayout.cs`; `godot/Scripts/Net/UpdateFlow.cs`,
  `LobbyScreen.UpdateDialog`; `tasks/E30-updates-spectators/p-two-build-run/NOTES.md` (numbers).

## Steps
1. Fetch and check the offered manifests when the offer arrives; plan off the main thread which files are on disk.
2. Estimate per set of ticked components; the dialog shows the total, and the package size until the plan is ready.
3. Tests: files on disk, equal files in two packages, a wrong manifest, resumed parts.
4. `docs/UPDATES.md` §4.

## Do not
- Do not change the messages or the default ticks.

## Verify
`python scripts/task.py test Game.Update.Tests "Download"`; expected: all pass. Client build 0 errors.

## Done when
- [ ] The dialog shows the estimate for the ticked components; the estimate is compared with a real run.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E30.r: …`.
