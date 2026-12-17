---
id: E30.u
title: "Watch overlay and downloads: cut footer, mod team names, figures, KB progress; remove PrepareOwnUpdates"
status: todo
estimate: 60m
depends: E30.o, E30.q, E30.r
scope: src/Game.Presentation/Modern/; godot/Scripts/Ui/Screens/; godot/Scripts/Net/; tests/Game.Presentation.Tests/; data/text/; tasks/E30-updates-spectators/u-watch-polish/
owner:
needs:
---

# E30.u Watch overlay and downloads: cut footer, mod team names, figures, KB progress; remove PrepareOwnUpdates

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The four details E30.o found are fixed and the empty method E30.q left is gone.

## Context
`tasks/E30-updates-spectators/o-smoke-break-mod/NOTES.md`, "Findings for others"; `q-lazy-host-deflate/NOTES.md`, handoff.

## Steps
1. 4:3: «Комната на версии 0.1.1: вы её зритель.» is cut on the 256 px canvas (`WaitingScreen.DrawInfo`): wrap it or shorten it.
2. `NetSession.StartHost` passes the registry's team names (`ServerOptions.TeamName`), so a mod team is «Волки», not «BRAZIL».
3. `WaitingLayout.Progress`: KB below 1 MB instead of «0.0 / 0.0 МБ».
4. The Watch overlay shows the teams' figures (RoomInfo field 11), as the other waiting screens do; a team this client lacks: none.
5. Remove the public empty `NetSession.PrepareOwnUpdates()` and its call in `JoinScreen.cs` (keep the private overload).

## Do not
- Check `tasks/ASSIGNMENTS.md` and the open E31 leaves first: they may hold `JoinScreen.cs`.

## Verify
`python scripts/task.py test Game.Presentation.Tests "Waiting"`: all pass; `scripts/Test-GodotClient.ps1 -Netplay -Shots <dir>`: exit 0,
`e30o-watch.png` and `e30o-mod.png` looked at in 4:3 and 16:9.

## Done when
- [ ] All five points hold; the screenshots were looked at.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E30.u: …`.
