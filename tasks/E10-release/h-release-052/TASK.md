---
id: E10.h
title: Release v0.5.2 with reception, knee and online input changes
status: done
estimate: 30m
depends: E10.g, E32.n
scope: CHANGELOG.md; src/Game.Net/Messages/HandshakeMessages.cs; docs/UPDATES.md; docs/NETPLAY.md; deploy/release/README.ru.txt; tasks/E10-release/h-release-052/
owner:
assignee: codex
needs:
---

# E10.h Release v0.5.2

## Goal
Publish a complete build of the latest integrated changes on GitHub.

## Context
The developer requested an updated release of all components after E32.n.

## Read first
- docs/BUILD.md, CHANGELOG.md, E10.f notes and the release scripts.

## Steps
1. Compare origin and published versions. Update version metadata and the Russian notes.
2. Run focused release checks. Build from the merged commit.
3. Check archive contents, manifests and startup. Push and verify the tag and release download.

## Do not
Commit local assets or change live infrastructure. Keep prior versions available.

## Verify
- Gameplay, network, update, content, presentation, server, OBS and Godot checks.
- Verify archive integrity, packaged versions and published bytes.

## Done when
- [ ] Release metadata and local tests are ready for a tagged build. Verify publication after the merge.
