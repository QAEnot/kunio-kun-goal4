# E14.d notes

Files: `godot/Scripts/Ui/Screens/MatchSettingsScreen.cs` (with `HalfTimeRow`), `MatchSettingsView.cs`, `godot/Scenes/Ui/MatchSettings.tscn`;
`MatchConfigs.With` takes the length, bot speed and weather; strings `settings.start`; `RomPicker.MatchSettingsSmoke`; team select -> this screen.

Screen (as mUqfcNAjMt): Время тайма? 2 / 3 / 4 мин and an own value (2-10 min, default shown 5 until chosen); Скорость ботов? Норма / Быстро /
Турбо; Влажность поля? 0-100 % by 20. Player 1; Start -> `MatchSettingsView.NextMatch` (then the weather, E14.e), B -> team select.
Own value: A starts editing (dotted line under the digits, as on the screenshot), left/right change the minutes, A or B ends.

Open: `MatchStarter` rejects bot speeds other than Normal (Fast/Turbo are a T358 addition, $070B, not ported): the screen stores them; the core
work is a separate task.

Tests: Godot smoke: MATCH SETTINGS ok (defaults, own value 5 -> 10 (stop) -> 9, bot Fast, humidity 40 %, config, back), other screens and match
ok. dotnet: Core 600/5, Presentation 160/5, Content 52, Oracle 87/1, Audio 51; 0 failed.
