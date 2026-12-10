---
id: E10.b
title: Release archive: game, team editor, server, packs and instructions in one zip; build guide
status: todo
estimate: 45m
depends:
scope: scripts/Build-Release.ps1; scripts/Export-Client.ps1; docs/BUILD.md; docs/DECISIONS.md; tasks/E10-release/b-release-archive/
owner:
assignee: claude
needs: rom
---

# E10.b Release archive: game, team editor, server, packs and instructions in one zip; build guide

## Goal
One command builds a fresh archive: the Windows game and team editor, the dedicated server (Windows and Linux), the current content
pack and Russian instructions. The developer strips what may be a legal problem before sharing. A guide lets the developer build it.

## Steps
1. `scripts/Build-Release.ps1`: pack rebuilt from the ROMs (or kept), client export, server publish, layout, README, zip.
2. `docs/BUILD.md` (Russian, for the developer); the rule in `docs/DECISIONS.md`.

## Do not
- No ROM data or built packs in the repository.

## Done when
- [ ] Goal reached; the archive built and its game, editor and server start; `NOTES.md` written.
