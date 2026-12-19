---
id: E10.f
title: Release v0.5.1 with the drawing tools, layers and player body editor
status: done
estimate: 30m
depends: E10.e, E27.t
scope: CHANGELOG.md; src/Game.Net/Messages/HandshakeMessages.cs; docs/UPDATES.md; docs/NETPLAY.md; deploy/release/README.ru.txt; tasks/E10-release/f-release-051/
owner:
assignee: codex
needs:
---

# E10.f Release v0.5.1

## Goal
Prepare, verify, push and publish the next patch release with the editor changes requested by the developer.

## Context
v0.5.0 is on origin. E27.r, E27.s and E27.t are integrated locally.

## Read first
- docs/BUILD.md, E10.e notes, CHANGELOG.md and docs/ART_EDITOR.ru.md.
- scripts/Build-Release.ps1, scripts/Publish-Release.ps1 and deploy/release/README.ru.txt.

## Steps
1. Fetch origin, compare the integrated branch and tags, bump the game version and document the mod format.
2. Run focused tests and merge. Build the Windows client and editor, updater, both servers and the pack.
3. Check the extracted archive and manifests, push the branch and publish the verified build and tag.

## Do not
- Do not commit generated assets, local mods, ROMs, packs or tools. Keep existing archives and tags.

## Verify
- Editor, network, server, updater, presentation, skill and OBS checks. Godot smoke.
- Four manifests, packaged startup checks and comparison with the published download.

## Done when
- [x] Metadata, documentation and tests ready for the release commit. Verify the archive and publication on that commit.
