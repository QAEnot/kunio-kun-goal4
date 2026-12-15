# E22.q notes

## Files
- `godot/Scripts/Ui/Screens/MatchSettingsScreen.cs`: `HalfTimeRow.RowGap` keeps T358's 16-px gap only when the row
  and the cursor's tile fit 256 px, otherwise 8 px; `Bounds()` for the smoke. Developer 2026-12-15: the dotted line
  under the own value ("5 мин") is drawn only while editing; the own value gets the picked mark like the others.
- `godot/Scripts/Boot/RomPicker.cs`: the match settings smoke checks the row's edges for the own value 5..10.

## Confirmed
- Five values with a 16-px gap are wider than the screen (E22.k); with 8 px they fit with the cursor.

## Tests
- Client build ok; client smoke run by `task.py finish`.
