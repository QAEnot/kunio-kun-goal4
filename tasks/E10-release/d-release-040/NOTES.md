# E10.d Release v0.4.0

## Changes and compatibility

- Bumped Hello.CurrentGameVersion from 0.3.1 to 0.4.0. Protocol 9 remains valid. E33.a sends ReportChunk only to clients requesting it through Hello field 4. Simulation 4 from E32.j differs from v0.3.1's simulation 2, so players need a matching simulation to join a match.
- Updated CHANGELOG.md, docs/UPDATES.md and docs/NETPLAY.md. Direct connections support updates. Mednafen requires matching local installations.
- Updated scripts/Build-Release.ps1, deploy/release/README.ru.txt, docs/BUILD.md and docs/REFEREE.ru.md. Include SKILLS, REFEREE and MEDNAFEN guides and only the three OBS/CSV runtime files under scripts/obs. The zip's README uses the game version from the client manifest and replaces the standalone preview instructions. Optional scripts and guides live outside the update components.
- The integrated tree included E32.j, E33.a and E34.b at 8be8845. The separate untracked tracker directory is outside the release.

## Verification

- [x] Game.Net.Tests 97 passed plus 1 relay test, Game.Core.Tests 20 passed, Game.Server.Tests 40 passed plus 1 relay test, Game.Update.Tests 60 passed. The two opt-in tests passed separately on the local loopback Mednafen-Server 0.5.2 fixture with KUNIO_MEDNAFEN_TEST_PORT=4046, including a 6v6 draft, spectator and dedicated host reconnect.
- [x] Python unittest discovery under scripts/obs passed 2/2. No new gameplay assumptions. The seven known failures from the earlier broad test run remain tracked separately in E33.b. The release checks use focused suites.
- [x] Version, release notes and packaging prepared for task.py finish and the client smoke.

## Post-merge checks

Build the archive from the merge so BUILD-INFO.txt points to the exact release commit. Check the extracted archive and its four component manifests, packs and client/server startup. Report the archive path and verification results alongside the release.
