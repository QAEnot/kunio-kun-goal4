# E10.e Release v0.5.0

## Changes
- Fetched origin and verified v0.4.0 at 263409f as the latest published release. The integrated branch includes E34.c and E35.a–c at bf51fa5.
- Updated Hello.CurrentGameVersion, CHANGELOG.md, docs/UPDATES.md and docs/NETPLAY.md. Protocol 9, simulation 6. v0.4.0 uses simulation 4. Direct sessions can offer the new version. Mednafen users install matching versions and mods manually.
- scripts/Build-Release.ps1, deploy/release/README.ru.txt and docs/BUILD.md now include CUSTOM_SKILLS.ru.md alongside the existing SKILLS, REFEREE, MEDNAFEN and OBS files. Local mods, the tracker folder, keys and raw source ROM files are outside the build inputs shipped as files. The release includes the classic pack in game and server per E10.c.
- Release tools use Godot 4.7.2 .NET with matching templates, .NET SDK 8.0.428, runtime 8.0.34 and LiteNetLib 2.1.5. Checked the supported line against the original package feeds. Keep the project's Godot 4.7 target and existing compile-only analyzers.

## Verification
- [x] Release metadata and packaging prepared. OBS Python tests 2/2. Network 112/112 and server 41/41 with the loopback-only Mednafen-Server 0.5.2 fixture. The fixture is a test dependency, never shipped.
- The task completion gate runs the above network and server tests plus core, content, presentation, updater checks and the post-merge Godot smoke. Focused checks as in E10.d. Unrelated broad-suite failures tracked by E33.b remain outside this task.

## Post-merge verification
- Build on the merged commit for matching BUILD-INFO, update packages, release tag and archive name. Check all four manifests, pack copies, clean extraction, Windows game/editor and server startup, probe and published asset digest. Only release the dedicated server binaries, no changes to any running infrastructure.
- No new gameplay assumptions. A live Linux server and an Internet match across physical machines are separate checks.
