---
id: E7.o
title: Team select of the registry: mod teams offered and played locally, hidden teams setting
status: done
estimate: 90m
depends: E7.j
scope: godot/Scripts/Ui/Screens/TeamSelect*; godot/Scripts/Ui/Screens/WeatherView.cs; godot/Scripts/Ui/Screens/InformationScreen.cs; godot/Scripts/Ui/Screens/ResultsView.cs; godot/Scripts/Ui/VersusArt.cs; godot/Scripts/Settings/ClientSettings.cs; godot/Scripts/Boot/KunioSession.cs; godot/Scripts/Boot/TeamChoice.cs; godot/Scripts/Boot/RomPicker.cs; tasks/E7-content-mods/o-team-select-registry/
owner:
assignee: claude
needs: rom
---

# E7.o Team select of the registry: mod teams offered and played locally, hidden teams setting

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`, `docs/CONTENT_PACKS.md` §3.19,
`tasks/E7-content-mods/j-team-loader/NOTES.md`.

## Goal
Team select of the free modes lists `ResolvedContent.Teams.Offered(hiddenTeams)` (classic teams, then mod teams), a picked mod team
plays the local match with its record, and the client setting `hiddenTeams` hides teams. The classic 4:3 game keeps the 14 teams.

## Context
E7.j built the registry and passes records to the local match (`KunioSession.StartTeams`). Today `MatchConfig` (teams 0-13, a byte
each in its bytes), `Series` (14-bit masks of used and banned teams, `Series.Version` 2) and `TeamSelectScreen.Order` count 14 teams.

## Steps
1. Team numbers past 13: `MatchConfig` keeps a registry index per side (0-13 classic as today) and the classic index of its look
   (`TeamEntry.ClassicIndex`) for `Teams.EngineTeam`/art; `Series` masks become sets of indexes (Version 3, read 2).
2. `TeamSelectScreen`: rows from the offered list, names `TeamEntry.Name(text)`; kits, sprites and VS art of a mod team use its
   `ClassicIndex` until E7.g.
3. `WeatherView.TryStart`: records `Teams.MatchRecords(left, right)` (host's team on the left, as `MatchStarter.Records`).
4. Setting `hiddenTeams` (stable ids) in the client settings; a toggle on team select or in settings.
5. Netplay screens keep the classic teams until E7.m.

## Do not
- Do not change Core reads (E7.i/E7.n) or the net protocol (E7.m).

## Verify
- Filtered tests of the touched classes; client smoke with a test mod pack holding one team.

## Done when
- [x] A mod team is offered, picked and played locally; hidden teams are not offered; tests pass (smoke; NOTES.md: step 1 done client-side).
