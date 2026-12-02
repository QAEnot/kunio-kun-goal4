# E14.i notes

## Files changed
- `src/Game.Presentation/Modern/Hud.cs`: the map dims every non-line tile by one NES brightness row (`Hud.Dim`, $2A -> $1A,
  ground $18 -> $08); line tiles keep the palette's lightest colour at full brightness. `Lightness` now ranks the grey/white $x0
  above the other colours of its row (sand $37 with $30 lines would otherwise pick $37). Marks: bots 2 x 2, the ball 3 x 3 in a
  dark rim, a human's player 4 x 4 in a white rim with the number box above it (below it at the top edge).
- `tests/Game.Presentation.Tests/Modern/HudTests.cs`: new mark sizes, number above or below, `Dim`, a dimmed field in the real-match test.
- `godot/Scripts/Input/PadReader.cs`: `IgnoreHeld()` masks the buttons held at that moment until they are released.
- `godot/Scripts/Ui/UiScreenView.cs`, `godot/Scripts/Loop/MatchRunner.cs`: call it when a screen or a match opens.
- `godot/Scripts/Ui/UiScreen.cs`: A moves the focus to the next focusable element (no wrap); on the last one it raises `Started`.
- `godot/Scripts/Ui/UiElements.cs`: `UiToggle` no longer uses A (left/right flip it).
- `godot/Scripts/Ui/Screens/MatchSettingsScreen.cs`: A on the own half time starts the editor; A in it ends and moves on.
- `godot/Scripts/Boot/RomPicker.cs`: the smokes check A moving on and A on the last row finishing the screen.

## Cause of the skipped screens
`UiScreen` starts with "nothing held", and every view reads the pads in its first `_Process`. The Start (or A) that closed the
previous screen was still held when the next one opened, so it counted as a new press there too: main menu -> team select passed,
match settings -> weather -> match started at once. The match likewise saw the held Start/A in its first frames.

## Confirmed
- The developer's review of 2026-12-02 (task card).

## Hypotheses / choices to confirm
- Mark sizes and the "one row darker" dimming are my choices for "a little larger" / "a little dimmer".
- "The own player" is read as every human's controlled player (the box with the human's number).

## Tests
- dotnet: Core 600 / 5 skipped, Presentation 167 / 5, Content 52, Oracle 87 / 1, Audio 51; 0 failed.
- Godot smoke `-Play -Skip 3000 -Autoplay`: all KUNIO SMOKE lines ok; `-Screen wide -Perf`: over8ms=0, max 6.2 ms.
- `IgnoreHeld` reads Godot input and has no headless test; to be checked by hand.
