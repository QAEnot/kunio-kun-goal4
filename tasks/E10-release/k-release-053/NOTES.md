# E10.k Release v0.5.3

## Changes
- [x] Prepared the release metadata and changelog for the requested local build. Both published branches and tag v0.5.2 point to f0fb5a8. The local branch through 09246ea also includes E22.r, E22.s and E22.t.
- Bumped Hello.CurrentGameVersion for the client and server, updated CHANGELOG.md, the Russian release README, NETPLAY and UPDATES. No change in Game.Core or the wire format since v0.5.2. Protocol 9 and simulation 9 remain compatible with v0.5.2 when content matches.
- The full local archive includes the game, team editor and updater for Windows x64, both dedicated servers, the classic pack, OBS tools and instructions. No external publication or running server changes requested.

## Verification
- OBS unit tests passed 2/2. Board and whitespace checks passed. The integrated gameplay client already passed 58 focused presentation tests, a complete match on both Windows export and project builds, and 152 network state checks in E22.t.
- Run the handshake, update manifest, updater and server release checks on the version change and the standard post-merge Godot smoke.
- [x] The build and archive checks follow the final merge so the exact commit can be recorded in BUILD-INFO. Report the archive, digest, manifest checks and startup results directly to the developer. Linux runtime behavior needs a Linux machine.
