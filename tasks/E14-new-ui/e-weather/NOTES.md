# E14.e notes

Files: `godot/Scripts/Ui/Screens/WeatherScreen.cs`, `WeatherView.cs` (`TryStart`, `Use`), `godot/Scenes/Ui/Weather.tscn`; `KunioSession.Config` /
`PadHumans`; `PpuFrameSource.Rules`; `MatchRunner` (rules, HUD pad humans and series wins, `Finish`: result into `Series`, back to the team
select); match settings -> weather; strings `weather.*`; `RomPicker.WeatherSmoke`.

Screen (as NamXgpiFwh): ♥ Погода ♥; Дождь Нет/Слабо/Средне/Сильно/Ливень; Сила ветра Нет/Слабо/Средне/Сильно/Буря; Покрытие поля Трава/Земля/Песок;
Молния and Смерч Нет/Редко/Средне/Часто; headers between dotted lines. Values are the config's (MatchStarter maps them to the weather bytes,
E13.b). Start: `MatchStarter.Start(config)`; if the engine cannot run the config (e.g. bot speed Fast/Turbo, more than two humans a team: E6)
the reason is shown in red under the rows; else the session plays that start state with `MatchRules` and the match scene opens.

The whole new flow now runs: boot "Новое меню" -> main menu -> team select -> match settings -> weather -> match (rules, pause, overtime,
penalties, HUD with pad humans and the series score) -> over: `Series.FinishGame(winner)` (the left side is the host team) -> team select.

Not done: PK training never ends (by design) and has no exit yet; leaving a match from the pause; half-time screens (the rules skip the
original's menu between halves); E14.g replaces the old Play.

Tests: Godot smoke: WEATHER ok (rows, refused Fast bots with message, a 1 vs 1 rules match started through MatchStarter reaches play in the
frame source with periodic A), other screens and match ok. dotnet: Core 600/5, Presentation 160/5, Content 52, Oracle 87/1, Audio 51.
