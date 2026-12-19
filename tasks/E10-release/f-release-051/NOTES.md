# E10.f Release v0.5.1

## Changes
- Fetched origin and verified v0.5.0 at c879aa2. The integrated branch includes E27.r, E27.s and E27.t at 6c1e06f.
- Bumped Hello.CurrentGameVersion to 0.5.1. Updated CHANGELOG.md, docs/UPDATES.md, docs/NETPLAY.md and deploy/release/README.ru.txt. Protocol stays at 9 and simulation at 6.
- Existing mods still open. To keep editable layers copy the entire mod directory. Body overrides and layers require a compatible client, editor and server. The release builder includes ART_EDITOR.ru.md in the archive.

## Verification
- [x] Release metadata and migration guidance prepared. Python tests for scripts/obs passed 2/2.
- Full Game.Net.Tests with the relay reproduced the four failures listed in E33.b (336/340 passed). MaxPlayersRejectsTheNextAuthAsFull, AnotherSimulationIsWelcomedFloorOnlyAndOfferedThePackagesOfItsPlatform, BotsBringTheBallToAGoalAndScore and AfterFiveMinutesTheSlotIsFreed were already present at ece6192. The release gate reruns the remaining 336 without changing any tests.
- The task completion gate checks the network and server with a loopback Mednafen-Server fixture, updater, editor data, presentation, skills, simulation golden match and Godot smoke. Focused checks as in E10.e. Existing unrelated issues remain tracked in E33.b.
- No new gameplay assumptions. Build the Windows game, editor and updater, Windows and Linux servers, classic pack, guides and OBS utilities on the merged commit. Check the extracted archive, all four manifests, Windows startup and the published download. No live server deployment.
