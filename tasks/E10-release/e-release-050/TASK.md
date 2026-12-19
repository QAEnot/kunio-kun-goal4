---
id: E10.e
title: Release v0.5.0 with the phase editor, skill interactions and Mednafen host migration
status: done
estimate: 40m
depends: E10.d, E34.c, E35.c
scope: CHANGELOG.md; src/Game.Net/Messages/HandshakeMessages.cs; docs/BUILD.md; docs/UPDATES.md; docs/NETPLAY.md; deploy/release/README.ru.txt; scripts/Build-Release.ps1; tasks/E10-release/e-release-050/
owner:
assignee: codex
needs:
---

# E10.e Release v0.5.0

## Goal
Build and publish a complete release from the current integrated branch on the developer's request.

## Context
v0.4.0 is on origin. The next release adds E34.c, E35.a, E35.b and E35.c.

## Read first
- docs/BUILD.md, CHANGELOG.md, tasks/E10-release/d-release-040/NOTES.md.
- scripts/Build-Release.ps1, scripts/Publish-Release.ps1 and deploy/release/README.ru.txt.

## Steps
1. Fetch origin, verify versions and included changes, update release metadata and guides.
2. Run focused tests, merge, rebuild the pack and programs from the merged commit.
3. Check the extracted archive and the update manifests, push the branch, publish the tag and verify the download.

## Do not
- Do not commit generated files, ROMs, packs or local tools. Keep existing archives and tags.

## Verify
- Protocol, skill, client, server, updater, editor, presentation, pack and OBS checks. Godot smoke.
- Four manifests, packaged startup checks and comparison of the downloaded archive with the local release.

## Done when
- [x] Version, notes, packaging and pre-merge checks complete. Verify final binaries and publication after the merge.
