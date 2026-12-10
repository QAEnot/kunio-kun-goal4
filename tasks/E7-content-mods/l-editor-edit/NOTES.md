# E7.l notes

## Done
- `src/Game.Content/Teams/TeamDraft.cs`: every §3.5 field of a registry team with its value (`Of`, `NewFrom`), names in both
  languages (classic: the pack text, cut to 16/8 characters), `Template` = the classic root (art), `ArtSheet` kept for a mod team
  saved back; `ToJson()` writes every field and checks the bytes with `TeamFile.Parse` (an out-of-range value is refused).
- `src/Game.Content/Packs/ModWriter.cs`: `SaveTeam` (mod found by manifest id or a new folder `mods/<id>`; manifest created with
  `requires` base `>=M.0.0 <M+1.0.0`; entry sha256/size; patch version +1 on each change; a new team may not take an existing
  file), `DeleteTeam` (file and entry removed; an emptied mod folder removed), `EditorPackId` = `my-teams`.
- Editor (`TeamEditorView`): fields as spin boxes / check boxes / line edits; the characters' tree with editable cells (names RU
  and EN, HP, speed A-D, contact 20/15/12/8, AI icon, skills, super by name, power); buttons New from this team / Save / Hide-Show /
  Delete (confirmation); a confirmation before dropping unsaved changes; classic teams read-only with a hint; the registry is
  loaded again after a save or a delete (a mod that no longer loads is named); the right side scrolls (1024 px window).
  Read-only list cells are drawn as text (Godot draws nothing in a non-editable list cell).
- Hide toggles `settings.HiddenTeams` (saved at once); deleting a hidden team drops it from the list.
- `RomPicker`: `PackPath` (pack loaded last), `--mods <folder>`; editor `--team <stable id>`.
- Smoke TEAM EDITOR: classic Save refused; new team from Brazil saved into a temporary mods folder (16 teams, HP $42 in the
  record), then deleted (15 teams, `my-teams` folder gone).

## Decisions taken here (report to the developer)
- New teams go into one mod `my-teams` ("Мои команды"); a mod team is saved into its own mod, even a downloaded one.
- The new team's id is `team-N` until the user changes it (field shown only before the first save; the stable id never changes later).
- The game shows a saved team after a restart (team select reads the registry at boot).

## Tests
- Game.Content.Tests `EditorDraftsSaveEditAndDelete`: drafts of the 14 classic teams saved as a mod load with the same records
  and names; duplicate refused; an edit (HP, super, weather, name) loads back and changes the gameplay hash; super $2D refused;
  deleting all 14 removes the mod and the hash is the base pack's again.

## Limits / open
- Characters' names are not checked against the font (§3.5 wants it); a character outside the font shows as a blank tile.
- The `extra` bits are shown, not edited; skills are a number (bits in the tooltip).
- Art (E7.f/g) is the template's.
