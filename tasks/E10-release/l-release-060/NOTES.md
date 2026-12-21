# E10.l Local release v0.6.0

## Changes and evidence
- The developer requested a fresh minor release. Local v0.5.3 points to 1b56dad. Both remote heads and the last remote release v0.5.2 point to f0fb5a8. The integrated branch includes E36, E37 and the E33 HUD changes through cf7f0fa.
- Changed Hello.CurrentGameVersion, CHANGELOG.md, deploy/release/README.ru.txt, docs/NETPLAY.md and docs/UPDATES.md. Message protocol and simulation stay at 9. Direct transport requires DTLS before Hello, so v0.5.x users must upgrade manually. The default local build has unsigned manifests. Installing executable updates through the server requires publisher trust.
- Created the worktree and linked private fixtures manually because the new card exists only on the task branch. No source assets or signing material in Git.

## Checks
- Passed 158 tests. Game.Net handshake, frozen floor, DTLS and direct delivery 30/30, Game.Update 66/66, server update release 3/3, simulation version and career 18/18, HUD, commentary and waiting screens 41/41. NuGet access was required for restore. Board and whitespace checks passed.
- This is a focused run. E37.f lists four earlier Game.Net baseline failures outside the filters. No assertion changes.

## Handoff
- Build from the final merge so BUILD-INFO records the exact source. Report the Godot smoke, clean extraction, four manifests, Windows runtime checks and SHA-256 with the archive. Linux runtime remains a separate check. No publishing or production key generation.
