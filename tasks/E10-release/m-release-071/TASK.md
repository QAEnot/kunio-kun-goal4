---
id: E10.m
title: Prepare v0.7.1 for publication with network career and stadium editing
status: done
estimate: 30m
depends: E10.l, E36.g, E25.ag, E33.i, E41.n
scope: CHANGELOG.md; src/Game.Net/Messages/HandshakeMessages.cs; docs/UPDATES.md; docs/NETPLAY.md; deploy/release/README.ru.txt; tasks/E10-release/m-release-071/; artifacts/
owner:
assignee: codex
needs:
---

# E10.m Release v0.7.1

## Goal
Prepare the requested patch release and publish the verified full archive on GitHub.

## Context
The latest published release is v0.7.0. Protocol and simulation have both changed.

## Read first
- E10 GROUP.md, docs/BUILD.md, E41.j NOTES.md and scripts/Publish-Release.ps1.

## Steps
1. Update the version, compatibility notes and player instructions.
2. Check the release changes and merge. Build and verify the archive from that merge.
3. Publish the branch, tag and release. Compare the hosted asset with the local ZIP.

## Do not
- Commit local assets, private data or builds. Leave existing releases intact.

## Verify
- Run filtered Release tests for versions, network career, penalties, commentary, stadiums, music and updates.
- Run Godot smoke and verify all four extracted manifests.

## Done when
- [ ] Release metadata and checks are recorded.
- [ ] Report the published artifact and digest to the developer after the merge.
