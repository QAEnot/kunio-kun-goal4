# E23.c notes

## Files
- `godot/Scripts/Settings/ClientSettings.cs`, `SettingsStore.cs` (`[gameplay] super_shots`, default Hack), `OptionsScreen.cs`
  (Controls tab: "Супер-удары: Хак (T358) / Оригинал (NES)"); `data/text/ru.json`, `en.json` (4 keys).
- `godot/Scripts/Loop/MatchRunner.cs`: an offline match of the new menus takes the setting into `KunioSession.Config` at start (as
  the view rule); `godot/Scripts/Ui/Screens/MatchConfigs.cs` keeps/sets the rule.
- `godot/Scripts/Net/NetSession.cs`: the in-client host's room config carries its setting; `LobbyScreen.cs` shows the room's rule.
- `src/Game.Net/Lobby/ConfigEdit.cs`: lobby edits keep the rule; the host's Settings edit carries its rule.
- `src/Game.Server/HostOptions.cs`, `HostCommand.cs`: `--shots hack|original` (default hack); `docs/NETPLAY.md` §11.
- Tests: `tests/Game.Net.Tests/Lobby/LobbyTests.cs` (TheShotRuleIsTheRoomsUntilTheHostChangesIt).

## Notes
- Guests do not use their own setting: the match plays the room's `MatchConfig.ShotRule` (`ClassicNetMatch.Create` -> `MatchRules`).
- The classic game (original menus, no `MatchConfig`) is unaffected.
- The game-style settings screen (E22.e, todo) should take this item over from the Godot-controls Options.

## Tests
- Game.Net.Tests "LobbyTests|MessageCodec": 64/64. Game.Server and the Godot client build; `host --shots maybe` is rejected.
- Client smoke by task.py finish (default Hack).
