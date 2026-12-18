---
id: E10.d
title: Build v0.4.0 with the match referee, OBS tools and Mednafen guides
status: done
estimate: 30m
depends: E10.c, E32.j, E33.a, E34.b
scope: CHANGELOG.md; src/Game.Net/Messages/HandshakeMessages.cs; docs/UPDATES.md; docs/NETPLAY.md; docs/BUILD.md; docs/REFEREE.ru.md; deploy/release/README.ru.txt; scripts/Build-Release.ps1; tasks/E10-release/d-release-040/
owner:
assignee: codex
needs:
---

# E10.d Build v0.4.0

## Goal
Build the requested minor release from the current integrated branch.

## Context
The previous release is v0.3.1. The branch now includes E32.j, E33.a and E34.b.

## Read first
- `docs/BUILD.md`, `CHANGELOG.md` and the three features' notes.
- `scripts/Build-Release.ps1` and `deploy/release/README.ru.txt`.

## Steps
1. Update the game version, compatibility notes and release notes.
2. Package the new guides and the OBS and CSV tools alongside the existing instructions.
3. Build from the merged commit and check the extracted zip.

## Do not
- Do not change simulation or protocol numbers, commit private inputs or artifacts, or include local tracker files.

## Verify
```
python scripts/task.py test Game.Net.Tests "HandshakeTests|FrozenFloorTests|MessageCodecTests|MednafenTests|RefereeHostTests|UpdateSmokeTests"
python scripts/task.py test Game.Core.Tests "SimulationVersionTests|BallShotStandingTests|RefereeFactTests"
python scripts/task.py test Game.Server.Tests
python scripts/task.py test Game.Update.Tests
python -B -m unittest discover -s scripts/obs
./scripts/Build-Release.ps1
```
Expect passing focused tests and client smoke. Verify all four manifests, pack copies, packaged guides and executables.

## Done when
- [ ] Update version and notes, pass focused checks and merge.
- [ ] Build and verify the release archive from the merge.
