# E32.f notes

## Files
- Core: `src/Game.Core/Flow/MatchConfig.cs` (version 4: `SkillRule` byte after the shot rule, default Hack), `MatchRules.cs`
  (`MatchRules(MatchConfig)` takes `config.SkillRule`).
- Client: `godot/Scripts/Settings/ClientSettings.cs`, `SettingsStore.cs` (`[gameplay] skills`, default hack);
  `Ui/Screens/SettingsMenuScreen.cs` (row «Навыки: Хак / Оригинал» after «Суперудары»; the main page's rows are 11 px apart so that
  18 rows in a room fit the 224 lines); `Ui/Screens/MatchConfigs.cs` (`skillRule:`); `Loop/MatchRunner.cs` (an offline match of the
  new menus takes the setting at start, as the shot rule); `Net/NetSession.cs` (the in-client host's room config carries its setting);
  `Net/LobbyScreen.cs` (line «Навыки: …», SameSettings compares it); `Ui/Screens/RoomSettingsScreen.cs` (host row «Навыки» at y 176);
  `Boot/RomPicker.cs` (settings smoke sets and checks it).
- Net: `src/Game.Net/Lobby/ConfigEdit.cs` (lobby edits keep the rule; the host's Settings edit carries it).
- Server: `HostOptions.cs` (`--skills hack|original`, also `skills` in server.conf), `HostCommand.cs`, `Admin/LiveConfig.cs`
  (admin-state.json `skills`), `Admin/AdminJson.cs`, `Admin/AdminSettings.cs` (`skills` field), `Admin/Web/app.js`, `i18n.js`;
  `deploy/server.conf` (commented `shots`/`skills` lines), `docs/NETPLAY.md` §11, `docs/ADMIN.md`.
- Texts: `data/text/ru.json`, `en.json` (`settings.skills`, `net.settings.skills`, `net.skills`; tips `editor.skill.20.tip`,
  `editor.skill.01.tip` for both modes); `docs/SKILLS.ru.md` (the setting; jump volley and lightning protection per mode).

## Notes
- Guests do not use their own setting: the match plays the room's `MatchConfig.SkillRule` (Start -> `ClassicNetMatch.Create` -> `MatchRules`).
- The classic game (original menus, no `MatchConfig`) is unaffected; the supers setting is unchanged.
- MatchConfig grew by 1 byte: Start 219..251, LobbyState <= 385.

## Tests
- Game.Net.Tests "LobbyTests|MessageCodec|ClassicNetMatchTests": 96/96 (new: TheSkillRuleIsTheRoomsUntilTheHostChangesIt,
  TheGuestsMatchTakesTheRoomsSkillRule). Game.Core.Tests "MatchConfigTests": 40/40 (SkillRuleRoundTripsAndReachesTheRules, v3 rejected).
  Game.Server.Tests "AdminActionTests|AdminWebTests|AdminHostTests": 15/15 (SkillRuleOptionAndAdminState). Godot client builds.
