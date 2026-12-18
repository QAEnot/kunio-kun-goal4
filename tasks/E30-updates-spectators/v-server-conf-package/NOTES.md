# E30.v notes

## Files
- `scripts/Build-Release.ps1`: the server folder gets `server.conf` (the operator's, in no manifest) and `server.default.conf` (the same
  text untouched, in both server manifests instead of `server.conf`). `-ManifestsOnly` on a release built before E30.v writes the
  missing `server.default.conf` from this checkout's `deploy/server.conf` and warns.
- `deploy/release/run-server.cmd`, `run-server.sh`: create `server.conf` from `server.default.conf` when there is none (a server
  downloaded into `versions/<v>/server/`), never overwrite it. `run-server.cmd` starts `"%~dp0Kunio.Game.Server.exe"` (see below).
- `deploy/server.conf`: header line on `server.default.conf`. `deploy/release/README.ru.txt`: the workaround of v0.3.0 replaced.
- `docs/UPDATES.md` §7, `docs/BUILD.md`: what the server manifests hold and why.
- `tests/Game.Server.Tests/UpdateReleaseTests.cs`: `AnEditedServerConfLeavesNoPackageOut`.

## Decisions
- The archive keeps a ready `server.conf` besides `server.default.conf`: an operator edits it before the first start, and every
  instruction that says «server.conf» (README, DEPLOY.md, systemd unit, `admin --config server.conf`) stays true. Only a downloaded
  server has none; its start script makes it.
- The SHA-256 check is unchanged: editing any other file of the server's package (exe, start scripts, `server.default.conf`,
  `DEPLOY.md`) still leaves that package out; README says so.
- Docker and systemd (`deploy/README.md`, the unit) take their config from the operator's folder, not from a release package: unchanged.

## Confirmed
- Release built from this branch (`-KeepPack`), unpacked, `server.conf` removed: `run-server.cmd` printed «Created server.conf», the
  file equals `server.default.conf`, the server listened. `update ..` and a room name switched on in `server.conf`, second start:
  the file kept, `update: 4 packages ready in 12.1 s`, no `left out`, room 'E30v-room' open.
- Both manifests: `DEPLOY.md, Kunio.Game.Server.exe|linux/Kunio.Game.Server, run-server.cmd|.sh, server.default.conf`.
- `run-server.sh` in Git Bash with a stand-in server: creates `server.conf`, keeps an edited one, without `server.default.conf` starts
  as before.
- `-ManifestsOnly` on a copy of the v0.3.0 release folder: warning, `server.default.conf` written, the server manifest lists it.

## Found on the way
- With `NoDefaultCurrentDirectoryInExePath=1` (set in this agent's shell, also possible on a player's machine) cmd does not look in the
  current folder, so `Kunio.Game.Server.exe host ...` in `run-server.cmd` was «not recognized». Now the full path `%~dp0...`.

## Not verified
- `run-server.sh` with the real Linux server (no Linux machine): only the script's logic with a stand-in.
- A client downloading a server package and starting it from `versions/<v>/server/` (E30.p takes the server package to staging and
  checks it, it does not start it).

## Tests
- `Game.Server.Tests` "UpdateRelease": 3/3 (1 new).
- The release check above (build 90 s, two server starts).

## Handoff
- The next release carries the fix; v0.3.0's servers still need the README's workaround (an untouched copy for `update`).
