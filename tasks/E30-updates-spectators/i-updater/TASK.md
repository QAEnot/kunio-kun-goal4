---
id: E30.i
title: "Kunio.Updater: install side by side, restart with --join, newest installed start"
status: done
estimate: 60m
depends: E30.h
scope: src/Kunio.Updater/; src/Game.Update/; tests/Game.Update.Tests/; Kunio.sln; godot/Scripts/Boot/; godot/Scripts/Net/UpdateFlow.cs; godot/Scripts/Net/JoinScreen.cs; godot/Scripts/Ui/Screens/JoinMenuScreen.cs; godot/Scripts/Ui/Screens/SettingsMenuScreen.cs; godot/Scripts/Settings/OptionsScreen.cs; data/text/ru.json; data/text/en.json; scripts/Build-Release.ps1; docs/BUILD.md; docs/UPDATES.md; tasks/E30-updates-spectators/i-updater/
owner:
needs:
---

# E30.i Kunio.Updater: install side by side, restart with --join, newest installed start

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`Kunio.Updater.exe` waits for the game to exit, moves the staging folder to `versions/<v>/`, copies `packs/` and `mods/`, starts the new client with `--join <address>`; the client accepts `--join`, lists installed versions in Settings → «Версии» and the root client starts the newest installed one unless the player chose another.

## Context
docs/UPDATES.md §7. Nothing is deleted (rollback = start the old one).

## Read first
- docs/UPDATES.md §7; the client boot (`godot/Scripts/Boot/`), the release script.

## Steps
1. Console project `src/Kunio.Updater` (net, single file, no Godot), args: pid, staging, target, exe, join address.
2. Client: `--join`, the versions list, the start redirect (with a `--no-redirect` escape).
3. Release: the updater next to Kunio.exe.
4. Smoke: stage a copy, run the updater, the new exe starts and joins.

## Do not
- Do not edit files outside `scope:`.

## Verify
`python scripts/task.py test Game.Update.Tests "Updater"`; expected: all pass.

## Done when
- [x] The goal holds; tests pass.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.i: …`.
