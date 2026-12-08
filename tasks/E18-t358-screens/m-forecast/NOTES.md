# E18.m notes: weather forecast as T358 02/88

## Files
- `godot/Scripts/Ui/Screens/ForecastScreen.cs`: the 02/88 layout; the field picture and the "1й тайм" line are gone.
- `data/text/ru.json`, `data/text/en.json`: `forecast.humidity` (Влажность поля / FIELD HUMIDITY), `forecast.exit` (Выход / EXIT).
  The claim widened the scope to these two files.

## Confirmed (capture `artifacts/t358/screens/locker/locker-27-0288-row3.png`, client y = capture y - 8)
- Ball of the title at (96, 16); the title text 1 px lower (y 17, x 112).
- Rows: "Label:" white at x 24, value white at x 192, glyph tops at y 41, 65, 89, 113, 137, 161 (24-px step, 1 px below the tile
  grid). Order: Влажность поля ("0%"), Дождь, Сила ветра, Покрытие поля, Молния, Смерч.
- "Выход": text at (208, 209); the marker "1" 2 px left of the usual cell (x 198).
- Pixel diff, client shot `flow-16-Forecast-p0` against the capture: only the colons (6 rows x 2 px each) and the surface value (the
  two runs had different weather), plus the client-only last row.

## Decisions
- The client's "Лужи" row stays as the 7th row (y 185); a value too long for x 192 ("Очень много") is moved left to end 8 px from the
  edge.
- Humidity shows the set value (`MatchConfig.Humidity`), also at half time.
- A, B or Start leave, as before (in T358 "Выход" is the only row, so A on it is the same).

## Hypotheses / open
- The hack's menu colon is a 1-px-dot tile, not the HUD colon `$6000/100` the font maps ":" to. Finding and adding the menu colon is a
  font follow-up (T358Font, outside this scope).
- Does T358 show the current field humidity at half time (not the set one)? Not probed.

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 errors, 0 warnings.
- `Test-GodotClient.ps1 -Pack scratchpad/pack18l`: SMOKE OK, FORECAST ok, FLOW ok (MainMenu > ... > Forecast > ... > Results).
