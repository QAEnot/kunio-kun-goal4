# E10.h Release v0.5.2

## Changes
- Fetched origin and verified v0.5.1 at 019cfdc. Integrated changes through 01c145d include E32.l, E32.m and E32.n.
- Updated Hello.CurrentGameVersion, CHANGELOG.md, docs/NETPLAY.md, docs/UPDATES.md and deploy/release/README.ru.txt. Protocol remains 9. Simulation version 9 replaces 6 in the previous release. Players and the server must update together.
- The full distribution includes the game, team editor and updater for Windows x64, Windows and Linux x64 servers, classic pack, OBS tools and guides. The developer requested publication on GitHub. No changes to running servers.

## Checks
- [x] Release metadata prepared. OBS tests passed 2/2. The integrated gameplay change passed 140 core and 102 network checks, Godot smoke and local netplay smoke (106 matching hashes).
- The release commit is gated on focused tests for the changed controls, handshake, rollback, manifests, server, editor, presentation, updater and the standard Godot smoke. The full unrelated suites are outside this gate (E33.b).
- After the merge, build from the exact tagged revision, verify clean extraction and all four manifests, check Windows startup and the published archive digest. Linux execution and play across physical machines are separate checks.
