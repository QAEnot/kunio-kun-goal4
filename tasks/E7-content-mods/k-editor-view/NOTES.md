# E7.k notes

## Done
- `ModSet` (Game.Content): mods of a folder (sub-folders with `manifest.json`), order = settings `Mods` then by name; each mod is
  resolved after the accepted ones and skipped with its error if it fails. Boot (`RomPicker.LoadPack`) loads them; the boot line
  names skipped mods (`boot.mod_skipped`). Folder: `mods/` next to the executable; Godot editor run: `artifacts/mods`.
- `ClientSettings.Mods` (order). `--pack <folder>` on the command line is the first pack candidate.
- `TeamSheet` (Game.Content): fields (stable id, look, AI set, formation 1 rule, scripted pose, kickoff flag, carrier AI, stadium,
  field group, weather row, music, palettes, series points) and 6 characters (number, name from the mod or the pack text
  `player.N.M`, HP, speed A-D, contact 20/15/12/8, AI class, skills, other bits, super, power).
- Editor: `godot/Scripts/TeamEditor/TeamEditorView.cs`, `Scenes/TeamEditor.tscn` (Godot controls built in code; strings
  `editor.*` RU/EN, drawn with Godot's font: FontTests excludes them). Team list (mod teams with `[pack]`, hidden ones marked), sheet.
- Opening: boot switches to it after loading when the executable's name contains `TeamEditor` or with `--team-editor`; F6 on the
  scene in the Godot editor loads the pack itself (`RomPicker.LoadContentOnce`). `Export-Client.ps1` copies `Kunio.exe/.pck` as
  `KunioTeamEditor.exe/.pck` and adds an empty `mods/`.

## Seen
Frame of the editor (Movie Maker, 1024x720): list of 14 teams, Japan 1's sheet with the players' names from the pack; the last
column scrolls at 1024 px.

## Tests
- `TeamRegistryTests` 7/7 (new: mods folder order and skipped broken mod, no mods = base hash; sheets of Brazil and of a mod team
  from Japan 2's template), `FontTests|TextTests|ContentPackTests` pass (33 in all).
- Smoke `KUNIO SMOKE TEAM EDITOR`: mods folder with the smoke mod and a broken one: 15 teams, 1 skipped, the mod team's sheet (HP $77),
  Brazil's sheet; client build 0 errors.

## Next
E7.q super preview and names; E7.r animations; E7.l editing (save as mod, hide/delete writes `HiddenTeams`/the mod).
