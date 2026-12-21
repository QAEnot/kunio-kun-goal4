---
id: E10.l
title: Prepare the local v0.6.0 release
status: done
estimate: 30m
depends: E10.k, E33.f, E36.c, E37.g
scope: CHANGELOG.md; src/Game.Net/Messages/HandshakeMessages.cs; docs/UPDATES.md; docs/NETPLAY.md; deploy/release/README.ru.txt; tasks/E10-release/l-release-060/; artifacts/
owner:
assignee: codex
needs:
---

# E10.l Release v0.6.0

## Goal
Build and verify a local archive with the requested minor version bump.

## Context
The integrated branch after v0.5.3 includes career, commentary, DTLS and publisher trust.

## Read first
- E10 GROUP.md, E10.k NOTES.md, docs/BUILD.md, docs/SECURITY.md and scripts/Build-Release.ps1.

## Steps
1. Bump the game version and document direct connection and update requirements.
2. Run focused tests and the client smoke. Build from the merge.
3. Check the archive in a clean folder and report the digest and runtime checks.

## Do not
- Publish, provision signing keys or commit builds or pack data.

## Verify
- Run handshake, transport, update, server and simulation version checks. Verify all four manifests.

## Done when
- [ ] Release metadata and migration notes are integrated.
- [ ] Report post-merge archive checks to the developer.
