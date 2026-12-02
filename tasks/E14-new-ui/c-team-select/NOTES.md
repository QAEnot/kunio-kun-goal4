# E14.c notes

Files: `godot/Scripts/Ui/Screens/TeamSelectScreen.cs`, `TeamSelectView.cs` (+ `MenuState`), `MatchConfigs.cs` (copy a config with changes; the
main menu uses it too), `godot/Scenes/Ui/TeamSelect.tscn`; `UiScreen.Handle` (screens with their own input), `UiColors.Used`; strings `team.<id>`
(14 names), `teams.*`; `RomPicker.TeamSelectSmoke`; research/notes/T358-LINEUP.md (team names in list order).

Team names (developer, 2026-12-02), T358 list order = ids 0, 2...13, 1: Япония 1, Италия, Германия, Аргентина, Бразилия, Камерун, Мексика,
Монголия, Тайланд, Англия, Гвинея, Сенегал, Корея, Япония 2. English names are ours (capitals).

Screen (after fZknLew5Uy / Nu6Io5fpAs): mode line ("Минибаттл (+от)(+пк)" or the PK mode), "n на n" (CPU for a team without humans); at the
start of a Minibattle series "Автобан? ▶Нет / Да NN" (player 1, left/right 0-10, A draws the bans through `Series.DrawBans`); then the tabs
Команды / Статистика (player 1's left/right) and two lists of five, cursor in the middle; series score.
- Team 1's list: pad 0; team 2's: pad 1; a CPU team 2 is chosen by player 1 after their own pick (B takes it back first).
- Rules are `Series`'s: banned teams are left out of the lists; used teams red but pickable; the same team twice only with AllowSameTeam.
- A picks (★ marks it), B takes back; both picked: A or Start of player 1 -> `Done(config)` with team0/team1 and the autoban count.
- Statistics tab: games, played and banned counts (the content of T358's tab was not studied; editor on SELECT not done).

Flow: main menu Start -> team select; Done keeps `TeamSelectView.NextMatch` and returns to the boot screen until E14.g starts the match; the series
lives for the run (`TeamSelectView.Series`).

Not done: team sprites at the bottom and the kit colour choice (shirt/shorts, then goalkeeper) — need E16; SELECT statistics editor.

Tests: Godot smoke: TEAM SELECT ok (autoban by player 1 only, 3 bans out of the lists, CPU pick by player 1, same team refused, take back, used
red, config; two humans with own cursors), MAIN MENU, UI, match ok. dotnet: Core 600/5, Presentation 160/5, Content 52, Oracle 87/1, Audio 51.
