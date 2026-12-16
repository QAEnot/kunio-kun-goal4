---
id: E10.c
title: GitHub release: tag, changelog and the release zip attached (scripts/Publish-Release.ps1, CHANGELOG.md)
status: done
estimate: 45m
depends: E10.b
scope: scripts/Publish-Release.ps1; CHANGELOG.md; docs/BUILD.md; godot/Scripts/Net/NoticeBanner.cs.uid; tasks/E10-release/c-github-release/
owner:
assignee: claude
needs: rom
---

# E10.c GitHub release: tag, changelog and the release zip attached

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Each release is a GitHub release in QAEnot/kunio-kun-goal4 (developer, 2026-12-16): a tag on the pushed commit, the
changelog section as its notes and the full zip from `scripts/Build-Release.ps1` attached (the developer chose the full
archive, classic pack included).

## Steps
1. `CHANGELOG.md` (Russian, for players and server hosts): one section per release, newest first.
2. `scripts/Publish-Release.ps1 -Tag <tag> -Zip <file>`: notes from the tag's CHANGELOG section, token from Git Credential
   Manager (never printed), create or reuse the release, upload or replace the asset.
3. `docs/BUILD.md`: how to publish.

## Do not
- No ROM data or built packs in the repository (the zip goes only to the release).
- Never print the token.

## Done when
- [ ] The script and the changelog merged; the release published with the zip; `NOTES.md` written.
