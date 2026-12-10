# E7.x notes

## Files
- `godot/Scripts/Ui/Screens/TeamSelectScreen.cs`: `TeamRow.Number` (registry number in a lobby) and `Pick`; the net pick sends the
  row's number; `ShowSide(..., number)` puts the cursor on the lobby's row (mod team by number, classic row for -1, own row for null).
- `godot/Scripts/Net/NetTeamSelectView.cs`: `Rows` = classic teams in T358's order, then the registry's mod teams with names and numbers
  (hidden teams are listed too: the room's registry, not the local list); the wished pick is compared with the lobby's number.
- `godot/Scripts/Boot/TeamChoice.cs`: `SetNet(config, modTeams)` (LobbyState/Start `ModTeams` → stable ids, only when the look matches).
- `NetLockerView`, `NetKitView`, `NetTacticsView`: the image team / faces of a mod team (`ImageTeam`, `FaceTeam`).
- `NetMatchRunner`: `SetArtTeam` per RAM side, as the offline `MatchRunner`.
- `NetSmoke`: without a mod team in the content, it loads the pack with a temp mods folder holding the smoke mod ("smoke/wolves",
  Brazil's look, HP $77) before hosting; side 1's pilot picks its registry number; the line gets `mod-team=ok smoke/wolves #14`
  (both clients' Start carry it); the folder is deleted at the end. `RomPicker.WriteSmokeMod` is internal now.

## Checked
- Client build: no errors or warnings.
- `--smoke-netplay --smoke-seconds 8`: `KUNIO SMOKE NETPLAY hashes-equal ... mod-team=ok smoke/wolves #14` (host and both clients
  agree on every checked state with the mod team's HP), all other smoke lines ok.

## Open
- The download (E7.w) shows only in the log line; no progress bar on the join screen.
- Kits saved per team (`settings.Kits`) still go by the look (a mod team shares its look's saved kit).
