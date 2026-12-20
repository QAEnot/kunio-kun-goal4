---
id: E10.k
title: Build v0.5.3 with the latest screen, transition and startup changes
status: done
estimate: 30m
depends: E10.j, E22.t
scope: CHANGELOG.md; src/Game.Net/Messages/HandshakeMessages.cs; docs/UPDATES.md; docs/NETPLAY.md; deploy/release/README.ru.txt; tasks/E10-release/k-release-053/; artifacts/
owner:
assignee: codex
needs:
---

# E10.k Release v0.5.3

## Goal
Build the latest integrated changes as a complete local release with a patch bump.

## Context
The developer requested a new build after the HUD, transitions and startup work. The previous tag is v0.5.2.

## Read first
- docs/BUILD.md, E10 GROUP.md and E10.h NOTES.md, CHANGELOG.md and scripts/Build-Release.ps1.

## Steps
1. Compare remote heads and release tags with the integrated branch. Bump the game version and update notes.
2. Run focused tests and the Godot smoke. Build a full archive from the merge.
3. Verify clean extraction, manifests, startup and server compatibility.

## Do not
- Publish externally, replace existing releases or commit any pack files.

## Verify
- Handshake, manifest and server checks. Verify all four components and a local probe with matching content.

## Done when
- [ ] Metadata, changelog and checks are ready for a local build from the final merge.
- [ ] Report final artifact checks after the merge.
