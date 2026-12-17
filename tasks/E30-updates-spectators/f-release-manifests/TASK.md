---
id: E30.f
title: "Release manifests: manifest.json per component in Build-Release.ps1, PackageManifest reader"
status: done
estimate: 60m
depends: E30.a
scope: scripts/Build-Release.ps1; scripts/Export-Client.ps1; src/Game.Update/; tests/Game.Update.Tests/; tools/Kunio.ReleaseManifest/; Kunio.sln; docs/BUILD.md; docs/UPDATES.md; tasks/E30-updates-spectators/f-release-manifests/
owner:
needs:
---

# E30.f Release manifests: manifest.json per component in Build-Release.ps1, PackageManifest reader

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Every release component (client, editor, server-windows-x64, server-linux-x64) has a `manifest.json` (docs/UPDATES.md §3) and an engine-free `Kunio.Game.Update.PackageManifest` reads, writes and verifies it (paths, sizes, SHA-256), keeping `signatures` unused.

## Context
No signing now (developer 2026-12-16); the field is kept for §8.

## Read first
- `scripts/Build-Release.ps1`, `Export-Client.ps1`, docs/BUILD.md; docs/UPDATES.md §3.

## Steps
1. New project `src/Game.Update` (net, no Godot) + tests project; add to the solution.
2. `PackageManifest` (parse strictly, path rules as net-mods E25.w, `Verify(dir)` → missing / wrong files, `Sha256` of the manifest bytes).
3. The release script writes the manifests (version, protocol, simulation version from the built assemblies or a small `--print-versions` of the server).
4. Tests: round trip, bad paths, verify a temp folder.

## Do not
- Do not edit files outside `scope:`.

## Verify
`python scripts/task.py test Game.Update.Tests "PackageManifest"`; expected: all pass.

## Done when
- [x] The goal holds; tests pass.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.f: …`.
