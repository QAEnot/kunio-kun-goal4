# E14.l notes

## Files changed
- `src/Game.Presentation/Modern/Hud.cs`: bot dots 2 x 2 in a 4 x 4 dark rim; `ShownTile` takes the PPU.
- `src/Game.Presentation/Modern/FieldLayer.cs`: `LeftJunctionColumn/RightJunctionColumn/JunctionRow`, `IsFrame`; a junction cell whose tile
  is a framed square in the current CHR is drawn as the other junction mirrored.
- `tests/Game.Presentation.Tests/Modern/FieldReadabilityTests.cs`: `PenaltyJunctionsAreNeverTheFramedSquare` (three surfaces, 6000 steps,
  both banks met); `FieldLayerTests`: the E14.k exclusion of the junction cell removed (the window equals the PPU again).
- `godot/Scripts/Ui/UiScreen.cs`, `UiElements.cs`: B goes to the previous focusable element, on the first one raises `Back`; `UiElement.Cancel`.
- `godot/Scripts/Ui/Screens/MatchSettingsScreen.cs`: B in the own half time's editor ends it (`Cancel`).
- `godot/Scripts/Boot/RomPicker.cs`: smokes for B.

## Confirmed
- E14.k's reading was wrong. The field's CHR bank follows the camera: in the left half's bank $8E is the left junction and $8F a framed
  square; in the right half's bank $8F is the right junction (and $8E a square). The console only shows the half its bank is for; the 16:9
  view drew the margins with the current bank. Measured over 6000 steps a surface: $8F is a square in about 16 600 field frames, $8E in
  700-940 (camera on the right half). E14.k mirrored $8E into the right cell always, which drew the square inside the window.
- The original's screens after the team choice (our power-on route, `artifacts/screens/original/`): 02/03 versus (both emblems; object 1
  walks, object 3 follows: `ClassicMenuScreen3`), 02/04 the locker room menu (`ClassicHalfTimeMenu`), 02/07 formation/substitutions/tactics
  (`ClassicMenuScreen7`, the screen T358 restyles: T358-LINEUP.md).

## Tests
- dotnet: Core 600 / 5 skipped, Presentation 176 / 5, Content 52, Oracle 87 / 1, Audio 51; 0 failed.
- Godot smoke `-Play -Skip 3000 -Autoplay`: all KUNIO SMOKE lines ok; `-Screen wide -Perf`: over8ms=0, max 4.6 ms.
