# E14.b notes

Files: `godot/Scripts/Ui/Screens/MainMenuScreen.cs` (screen + `ToConfig`), `MainMenuView.cs`, `godot/Scenes/Ui/MainMenu.tscn`; kit additions in
`UiElements.cs` (`UiOptionGrid`: values at any place; `UiToggle`; virtual `Step`/`Activate`) and `UiScreen.cs` (A goes to the element first,
`Started` on Start); strings `menu.*`, `boot.new_menu`; boot button "Новое меню (предпросмотр)"; smoke `RomPicker.MainMenuSmoke`.

Screen (after 0EiToiAia7, 256 x 224): Количество игроков — Команда 1 / 2: 1-6 or CPU (CPU vs CPU allowed); Режим игры — Минибаттл with
+пенальти / +овертаймы (toggles, grey and skipped unless Minibattle), ПК: турнир, ПК: тренировка; Смена игроков на SELECT — Нет / Да; Выбор хоста —
1P (series score) 2P. Player 1 steers; Start gives `ToConfig()`: these rows over the config it started from (teams, lengths, weather kept; line-ups
kept when their number of humans fits, else the default ones). Defaults are `MatchConfig`'s: 1 vs 1, minibattle, overtime and penalties on,
SELECT off, host 1P.

Not done: Start stores the config (`MainMenuView.Chosen`) and returns to the boot screen; team select (E14.c) and the match start from the
config (E14.g) take it from there. The series score shown is 00-00 until the series is wired (E14.c/g). The SELECT meaning per mode (developer,
2026-12-01) is the match's, not the menu's.

Tests: Godot smoke `-Play -Skip 3000 -Autoplay`: MAIN MENU ok (defaults, every row, toggles skipped in PK modes, Start -> PK training config),
UI ok, match ok. dotnet: Core 600/5, Presentation 160/5, Content 52, Oracle 87/1, Audio 51; 0 failed.
