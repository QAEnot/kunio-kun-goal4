# E7.o notes

## Design (instead of step 1)
`MatchConfig` and `Series` stay on the 14 classic teams: their bytes are network messages (E7.m changes the protocol). A mod team
plays as its look (`TeamEntry.ClassicIndex`) in the config; the client holds its stable id beside it:
- `godot/Scripts/Boot/TeamChoice.cs`: stable id per config team, applied only while the config's team is still that look (a config
  changed elsewhere plays the classic team); `Name`, `Entry`, `Records` (host's team on the left); cleared by `ResetGame`.
- `TeamSelectScreen`: `TeamRow(Look, StableId, Name)` list (`rows` null: the classic `Order`, as the lobby uses), `UnderRow`,
  `VisibleRows`, `PickedId`; `Visible()`/`Under()` still give looks (smoke and lobby unchanged).
- `TeamSelectView.Rows(settings)`: classic teams in T358 order, then the registry's mod teams, without `HiddenTeams`; Done stores
  the picks in `TeamChoice`.
- `WeatherView.TryStart`: `MatchStarter.Start(..., TeamChoice.Records)` when a side is a mod team (then `KunioSession.StartTeams`).
- Names of mod teams: team select, information line, results, VS screen (upper case, font-drawn).
- `ClientSettings.HiddenTeams` (stable ids).

## Limits (until later leaves)
- A mod team shares its look's series marks (used, banned) and remembered kit; a mod team and its template cannot meet unless the
  same team is allowed (mirror matches later, decision 2026-12-10).
- No hide toggle in the UI yet: the setting is in the settings file; the editor's hide/delete (E7.l) writes it.
- Lobby/netplay: classic teams only (E7.m). Art, faces, sprites: the look's (E7.g).

## Tests
- Client smoke `KUNIO SMOKE MOD TEAM`: a temporary mod pack with one team (template Brazil, HP $77): 15 rows with the mod team
  last, hidden setting leaves 13 (mod + Korea hidden), picked on team select (autoban answered, cursor up to the last row),
  `PickedId`, the match start has HP $77 on the mod side only, names on both sides; the rest of the smoke unchanged.
- Client build 0 errors. No Core change.
