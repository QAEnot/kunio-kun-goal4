---
id: E7.k
title: Team editor exe (view): mods folder loading, team list and team sheet (behaviour, environment, characters, stats, supers)
status: done
estimate: 90m
depends: E7.o
scope: src/Game.Content/Teams/; tests/Game.Content.Tests/Teams/; godot/Scripts/TeamEditor/; godot/Scenes/TeamEditor.tscn; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Boot/KunioSession.cs; godot/Scripts/Settings/ClientSettings.cs; data/text/; scripts/Export-Client.ps1; tasks/E7-content-mods/k-editor-view/; src/Game.Content/Packs/ModSet.cs; tests/Game.Content.Tests/FontTests.cs
owner:
assignee: claude
needs: rom
---

# E7.k Team editor exe (view): mods folder loading, team list and team sheet

Before you start: read `tasks/README.md`, `AGENTS.md`, `docs/CONTENT_PACKS.md` §3.5, §3.19, §4, `tasks/E7-content-mods/o-team-select-registry/NOTES.md`.

## Goal
The client loads the mods of the `mods/` folder (so mod teams reach team select outside the smoke), and a team editor exe shows the
registry: every team with its behaviour, environment, palettes and its 6 characters (names, HP, speed, contact, AI class, skills,
super and power). Read-only; editing is E7.l, super previews E7.q, animations E7.r.

## Decisions (claude, 2026-12-10, reported to the developer)
- The editor is the client's executable copied as `KunioTeamEditor.exe` (same `.pck`): it opens the editor by its file name, or by
  `--team-editor`; `project.godot` is not touched.
- Mods: `mods/<folder>/manifest.json` next to the executable (Godot editor run: `artifacts/mods`). Order: the settings list `Mods`,
  folders not in it appended by name; a mod that fails is skipped with its error shown (the others still load).

## Steps
1. `ModFolder` (client): find mods, order, resolve one by one skipping failures; `RomPicker.LoadPack` uses it; boot line shows mods.
2. `TeamSheet` (Game.Content): the values of a `TeamEntry` for display (fields, characters, skill bits, names via text keys).
3. `godot/Scripts/TeamEditor/TeamEditorView.cs` + `Scenes/TeamEditor.tscn`: Godot controls built in code; list (hidden teams
   marked), sheet; RU/EN strings `editor.*`.
4. `Export-Client.ps1`: copy `Kunio.exe`/`.pck` as `KunioTeamEditor.*`; an empty `mods/` folder.
5. Smoke: the editor view with a temporary mod shows 15 teams and the mod team's sheet.

## Done when
- [x] Mods load in the client; editor exe shows every team's sheet; tests and smoke pass.
