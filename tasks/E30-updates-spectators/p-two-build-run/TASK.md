---
id: E30.p
title: "Release check: two builds of different versions over real UDP (offer, download, restart, --join)"
status: done
estimate: 60m
depends: E30.k, E30.m, E30.n
scope: scripts/Test-UpdateRelease.ps1; tasks/E30-updates-spectators/p-two-build-run/; godot/Scripts/Net/UpdateReleaseSmoke.cs, JoinScreen.cs, LobbyScreen.cs, godot/Scripts/Boot/RomPicker.cs (test-only hook, see NOTES.md)
owner:
needs:
---

# E30.p Release check: two builds of different versions over real UDP

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A script builds two releases that differ in game version (A old, B new, `Build-Release.ps1` with a version override into
temp folders), starts B's dedicated server with `--update` on localhost over real UDP, and drives A's client: the offer
dialog, a download on channel 2 (Bulk), the staged packages, `Kunio.Updater` moving them into `versions/<B>/`, the restart
with `--join` and the prefilled join screen, then the root `game/` starting the newest version. Decline and watch is
checked by a second A client.

## Context
Everything up to now ran in-process (E30.k) or with same-version clients (netplay smoke); channel 2 on real UDP, the
updater, the redirect and `--join` were never run on a release (E30.g, E30.i, E30.m NOTES.md).

## Read first
- `docs/UPDATES.md` §4, §7; `scripts/Build-Release.ps1` (`-ManifestsOnly`, version), `tasks/E30-updates-spectators/i-updater/NOTES.md`.
- `scripts/Test-GodotClient.ps1` for how the client is driven headless with screenshots.

## Steps
1. `scripts/Test-UpdateRelease.ps1`: two builds into `%TEMP%`, B's server with `--update <B>`, A clients with smoke
   flags that accept / decline the offer.
2. Assert: staged files' SHA-256 = B's manifest, `.complete-*` markers, `versions/<B>/game/` after the updater, the new client
   started with `--no-redirect --join`, the root start goes to B; the declining client watches.
3. Measure the download time and the rate (log it; expect about 4 MB/s outside a match).
4. Screenshots of the offer dialog, the download, the join screen after the restart; look at them.

## Do not
- Do not edit files outside `scope:`; do not commit the builds; no push.

## Verify
`pwsh scripts/Test-UpdateRelease.ps1` (or Windows PowerShell): prints `UPDATE RELEASE ok` with the numbers.

## Done when
- [x] The run passes end to end; numbers and screenshots in NOTES.md.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.p: …`.
