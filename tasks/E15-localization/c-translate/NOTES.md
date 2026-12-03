# E15.c notes

## Survey (2026-12-03)
- `data/text/en.json` and `ru.json` already had 176 ids each, every one translated: Options, buttons, HUD, in-match dialogs (half
  time, bot speed, field humidity), main menu, team select, match settings, weather, locker room, music, forecast, tactics, game
  plan, results, the 14 team names. Players' names come from the pack (`player.<team>.<card>`, E14.h.3, ROM-derived, not in git).
- Literals still in the client's code, now ids:
  - Tactics screen position labels GK/DF/MF/FW → `tactics.role.*` (RU ВР/ЗЩ/ПЗ/НП: our choice, to be confirmed by the developer).
  - Boot screen (`Boot.tscn` labels and buttons, file dialog titles, every message of `RomPicker`) → `boot.*`; the scene keeps
    English as the editor preview, `RomPicker.ApplyText` sets the settings' language. The hint's developer sentence only in debug
    builds (`boot.hint_developer`).
  - The match scene's error line → `match.no_data`, `match.core_stopped`.
- Left in English on purpose: the debug status line and window title of the match scene (step counters), log lines, smoke output,
  exception texts inside messages (they come from .NET/the loader).

## Files
- `data/text/en.json`, `ru.json`: +25 ids (201 each).
- `godot/Scripts/Ui/Screens/TacticsScreen.cs`, `godot/Scripts/Boot/RomPicker.cs`, `godot/Scripts/Loop/MatchRunner.cs`.
- Tests: `tests/Game.Content.Tests/TextTests.cs` (+`EveryIdTheCodeNamesIsInTheTables`), `FontTests.cs` (the Godot-font ids are not
  required in the pixel font).

## Hypotheses / open
- Texts the original's code draws from ROM tiles on screens the new modes still show as the console frame (score sub-screens after a
  goal, `$59` = 5 or >= 8, and the original's own screens) are not text ids: they change when those screens are redrawn by the
  modern view (E14 follow-ups). Not surveyed screen by screen here.
- RU position abbreviations ВР/ЗЩ/ПЗ/НП are not taken from T358 (its tactics screen notes do not record labels).

## Tests
- `Game.Content.Tests` (TextTests, FontTests, PlayerNames): 26 passed. The new test found 150+ ids named in the code, all in the
  tables; families team.0-13, forecast.level0-5, music.tune0-7 complete; RU/EN same ids and placeholders (existing test).
- `Test-GodotClient.ps1 -Flow`: OK (all screens, tactics included). Headless launch of the boot scene (60 frames): no errors.

## Handoff
- When a screen is redrawn by the modern view, add its ids in both files; `EveryIdTheCodeNamesIsInTheTables` catches a missing one.
