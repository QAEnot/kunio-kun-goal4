# E18.k notes: information screen as T358 02/89

## Files
- `godot/Scripts/Ui/Screens/InformationScreen.cs` (new): the 02/89 layout, read only; A, B or Start close it.
- `godot/Scripts/Ui/Screens/InformationView.cs` (new), `godot/Scenes/Ui/Information.tscn` (new): shows it to the locker room's
  captain, back to the locker room; the score from the held match.
- `godot/Scripts/Ui/Screens/LockerRoomView.cs`: "Информация" enabled and opens the screen.
- `godot/Scripts/Debug/FlowPilot.cs`: the locker tour visits Information (after Weather), leaves it with B.
- `data/text/ru.json`, `data/text/en.json`: `info.*` (the claim widened the scope to these two files).

## Confirmed (capture `artifacts/t358/screens/locker/locker-34-0289-row4.png`, client y = capture y - 8)
- Title: ball at (80, 16), "Информация" at x 96.
- Rows at y 40, 64, 88, 112, 136, each one string from x 16: "Label:" + two spaces + value.
  Режим: "Минибаттл (+от)(+пк)" (one space, then the two flags together); Переключение на SELECT: Нет;
  Кол-во игроков: "1 на 1"; Время тайма: "2 Минуты"; Скорость ботов: Норма.
- "⚽ Текущий матч:" at y 160, x 72: centred on a tile without its colon. "Япония 1 00-00 Италия" at y 184, x 40, centred on a tile.
  The "1" is part of the team name "Япония 1", not a half.
- "Выход" at (208, 208), the marker at x 198 (as 02/88).
- Pixel diff against the client shot `flow-18-Information-p0`: the current-match line differs by 1 px. Other differences:
  - the ball's black outline and the 1-px menu colon (font follow-ups, as E18.m);
  - this run's settings: no overtime or penalty flags, a CPU team.

## Hypotheses / open
- How the hack shows the penalty modes (flags? "РК:Турнирные" only?) and a CPU side ("CPU"?) was not captured. The client writes the
  mode's own name, and "CPU" for a side without humans.
- Minute forms "1 Минута / 2 Минуты / 5 Минут" are inferred from one capture ("2 Минуты").
- The score is `$052E`/`$052F` of the held match as hex BCD ("00-00" before the first half), left = host team, as MatchRunner reads it.

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 errors, 0 warnings.
- `Test-GodotClient.ps1 -Pack scratchpad/pack18l`: SMOKE OK; FLOW ok, 6 locker rooms
  (... LockerRoom > Forecast > LockerRoom > Information > LockerRoom > Music ...).
