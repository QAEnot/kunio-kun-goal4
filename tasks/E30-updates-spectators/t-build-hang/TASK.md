---
id: E30.t
title: "Build-Release.ps1 waits up to 15 minutes after a finished export"
status: todo
estimate: 30m
depends: E30.p
scope: scripts/Build-Release.ps1; scripts/Export-Client.ps1; scripts/Test-UpdateRelease.ps1; tasks/E30-updates-spectators/t-build-hang/
owner:
needs:
---

# E30.t Build-Release.ps1 waits up to 15 minutes after a finished export

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A release build ends when its work is done (about 2 minutes), also when started on its own.

## Context
E30.p saw the Godot console wrapper stay after the export had logged `DONE`, probably waiting for the MSBuild nodes and the compiler
server the export started. With `MSBUILDDISABLENODEREUSE=1` and `UseSharedCompilation=false`, set only in `Test-UpdateRelease.ps1`, a
build takes about 110 s.

## Steps
1. Set both variables around the Godot export in `Export-Client.ps1` / `Build-Release.ps1` and restore them afterwards.
2. Remove the workaround from `Test-UpdateRelease.ps1`.
3. Build twice from a clean shell and note the times.

## Do not
- Do not stop dotnet or MSBuild processes the script did not start.

## Verify
`scripts/Build-Release.ps1 -Out <temp folder>` twice: each ends within about 3 minutes, the zip and the manifests are there.

## Done when
- [ ] Two builds in a row end without the wait; times in NOTES.md.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E30.t: …`.
