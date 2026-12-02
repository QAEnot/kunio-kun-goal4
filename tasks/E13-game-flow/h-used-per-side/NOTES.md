# E13.h notes

## Files
- `src/Game.Core/Flow/Series.cs`: played teams per side (`IsUsed(side, team)`, `SetUsed(side, team, used)`); `FinishGame` marks
  each side's pick for that side. Binary form version 2, 18 bytes: side 1's mask appended at 16-17 (offsets of the rest unchanged);
  version 1 is rejected (the form is not stored anywhere yet).
- `godot/Scripts/Ui/Screens/TeamSelectScreen.cs`: each list colours by its own side; the statistics tab counts teams played by
  either side.
- `godot/Scripts/Boot/RomPicker.cs` (team select smoke): marks for side 0.
- `tests/Game.Core.Tests/Flow/SeriesTests.cs`: per-side marks, round trip with both masks, bad bytes (old version, side 1 bits).

## Tests
- `SeriesTests|MatchConfig`: 44 passed.
- `Test-GodotClient.ps1`: OK (TEAM SELECT ok); `-Flow`: OK (2-1, two locker rooms, results).
