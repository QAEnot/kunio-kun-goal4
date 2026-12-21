---
id: E41.j
title: Include the approved NSF collection in release archives
status: done
estimate: 30m
depends: E41.i
scope: scripts/Build-Release.ps1; tools/Kunio.PackBuilder/; docs/DECISIONS.md; docs/BUILD.md; deploy/release/README.ru.txt; tests/Game.Content.Tests/MusicLibraryTests.cs; tasks/E41-content-editor/j-music-release/
owner:
assignee: codex
needs:
---

## Goal
Include the approved music library in future game release ZIPs.
## Context
The developer confirmed permission on 2026-12-21 after the v0.7.0 release.
## Read first
E41 GROUP.md, NsfCollection, MusicLibrary and Build-Release.ps1.
## Steps
1. Build a client-only library using the editor import rules and verify it on disk.
2. Keep personal edits separate. Document the release decision and inputs.
## Do not
Commit music files, alter the published release or bundle personal mods.
## Verify
Run MusicLibraryTests, check malformed and missing input, inspect a local archive with the actual collection.
## Done when
- [x] The library appears in the game and stays out of the server folder.
