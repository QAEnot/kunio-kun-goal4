---
id: E7.j
title: Loader and registry: team files, classic teams by stable id, team lists of every mode, hidden teams
status: done
estimate: 60m
depends: E7.h, E7.i
scope: src/Game.Content/Teams/; src/Game.Content/Packs/; src/Game.Core/Teams/; src/Game.Core/Flow/MatchStarter.cs; godot/Scripts/Ui/Screens/TeamSelect*; godot/Scripts/Ui/Screens/WeatherView.cs; godot/Scripts/Video/PpuFrameSource.cs; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Boot/KunioSession.cs; godot/Scripts/Boot/RomPicker.cs; tests/Game.Content.Tests/Packs/; docs/DECISIONS.md; tasks/E7-content-mods/GROUP.md; tasks/E7-content-mods/n-core-display-reads/; tasks/E7-content-mods/o-team-select-registry/; tests/Game.Content.Tests/Teams/; tasks/E7-content-mods/j-team-loader/
owner:
assignee: claude
needs: 
---

# E7.j Loader and registry: team files, classic teams by stable id, team lists of every mode, hidden teams

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`, `docs/CONTENT_PACKS.md` §3.5, §3.19.

## Goal
The pack loader reads `team` files into `TeamRecord`s (E7.i), the registry lists the 14 classic teams plus mod teams by stable id,
team select of the free modes offers it without hidden teams, and a mod team plays a local match.

## Context
E7.h fixed the format; E7.i gave Core the per-side record. Series and netplay come after (split here if needed: series progress
by stable id; E7.m netplay).

## Read first
- `docs/CONTENT_PACKS.md` §3.5, §3.19, §6, §8; `src/Game.Content/Packs/ContentPack.cs`, `PackManifest.cs`; `src/Game.Core/Teams/`.

## Steps
1. `src/Game.Content/Teams/TeamFile.cs`: parse and validate (§3.5 errors), apply `template`, build `TeamRecord`.
2. `TeamRegistry`: classic ids (fix the 14 names), mod teams in load order, `hiddenTeams`; canonical record bytes into the
   gameplay hash.
3. Team select reads the registry; a match config carries stable ids.
4. Tests: classic team written as a file with `template` = itself round-trips to the same record; duplicate/unknown template
   errors; a mod team appears after the classic ones; a hidden team is not offered.

## Do not
- Do not change Core reads (E7.i) or the art (E7.g).

## Verify
- Filtered tests of `Game.Content.Tests` Teams; client smoke with a test mod team.

## Done when
- [x] Loader, registry, records in the local client; tests pass; team select carded as E7.o (NOTES.md), netplay E7.m.
