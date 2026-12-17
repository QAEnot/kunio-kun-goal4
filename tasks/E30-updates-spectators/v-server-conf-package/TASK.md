---
id: E30.v
title: "A server with an edited server.conf still offers its own packages: ship server.default.conf in the manifest, create server.conf on the first run"
status: todo
estimate: 45m
depends: E30.f, E30.g, E30.u
scope: scripts/Build-Release.ps1; deploy/; docs/UPDATES.md; docs/BUILD.md; tests/Game.Server.Tests/; tasks/E30-updates-spectators/v-server-conf-package/
owner:
needs:
---

# E30.v A server with an edited server.conf still offers its own packages

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
With `update ..` in an edited `server.conf` the dedicated server offers all four packages, and the operator's settings never travel
to a player.

## Context
Found while checking the archive of v0.3.0 (2026-12-17): the log of a server started from the release with one edited line says
`update: left out: server-windows-x64: server.conf: size 1539, the manifest says 1541` (the same for linux), client and editor are
offered. `server.conf` is in both server manifests (`$shared` in `Build-Release.ps1`, `Write-Manifests`), and `update` can only be
switched on by editing it, so the documented `update ..` always loses the server packages. The check itself is right
(`UpdateStore`: a package with a different file is left out): do not loosen it. The workaround is described in
`deploy/release/README.ru.txt` (section «ОБНОВЛЕНИЯ») and in the v0.3.0 notes: `update` names an untouched copy of the release.

## Read first
- `scripts/Build-Release.ps1`: `Write-Manifests`, step 3 (the server folder).
- `deploy/release/run-server.cmd`, `run-server.sh`: they already create `key.txt` on the first run.
- `src/Game.Server/UpdateRelease.cs`, `docs/UPDATES.md` §3, §4, §7 (a downloaded server lands in `versions/<v>/server/`).

## Steps
1. The release ships `server/server.default.conf` (the text of `deploy/server.conf`), listed in both server manifests instead of
   `server.conf`.
2. `run-server.cmd` and `run-server.sh` copy it to `server.conf` when there is none, as they do for `key.txt`; an existing
   `server.conf` is never touched. Decide whether the archive also holds a ready `server.conf` outside the manifests (an operator
   edits it before the first start) and write the reason down.
3. Check the other users of the file: `deploy/README.md`, Docker, systemd, `AdminCli` (`./server.conf`), `-ManifestsOnly` on an older
   release.
4. Replace the workaround in `README.ru.txt`; update `docs/UPDATES.md`, `docs/BUILD.md`. Leave the v0.3.0 section of `CHANGELOG.md`.
5. Test in `UpdateReleaseTests`: an edited `server.conf` next to the manifests, all packages are offered and no package names it.

## Do not
- Do not loosen the SHA-256 check, and do not re-write manifests on the operator's machine.
- Do not publish a release: the developer asks for each one.

## Verify
- `python scripts/task.py test Game.Server.Tests "UpdateRelease"`.
- `./scripts/Build-Release.ps1 -KeepPack -Out <temp folder>`, unpack the zip, start `run-server.cmd` (creates `server.conf`), switch
  `update ..` on, start again: the log says `4 packages ready` and has no `left out`.

## Done when
- [ ] The log above, from an unpacked archive with an edited `server.conf`.
- [ ] A second start keeps the edited `server.conf`; `run-server.sh` checked too, or NOTES.md says that it was not run.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E30.v: …`.
