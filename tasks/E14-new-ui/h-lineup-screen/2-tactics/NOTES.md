# E14.h.2 notes

## Files changed
- `src/Game.Core/Flow/PlayerCards.cs` (new): `PlayerCards.Read(rom, T358 team, character)` -> HP, strength (20 − 4n as T358 shows),
  speed class (A-D), behaviour icon (? ♥ × ★), from the roster record of 01:BD18 (the bytes far $1F loads).
- `tests/Game.Core.Tests/Flow/PlayerCardsTests.cs` (new): Japan 1's six cards equal T358's screen ("50 16 B ★" …); every team in range.
- `godot/Scripts/Ui/Screens/TacticsScreen.cs`, `TacticsView.cs`, `godot/Scenes/Ui/Tactics.tscn` (new): the screen (formation question,
  list, substitution question, six cards; A marks and swaps two positions' characters; B steps back; Start ends) and its view (the
  config's line-up of the locker room's team; the result goes into the session config).
- `godot/Scripts/Ui/Screens/LockerRoomView.cs`: Тактика enabled; after both captains `MatchStarter` runs again on the changed config.
- `godot/Scripts/Ui/Screens/LockerRoomScreen.cs`: doc. `MatchConfigs.With`: `lineup0`, `lineup1`.
- `data/text/{ru,en}.json`: `tactics.*`. `data/font/extra.json`: our own "×" glyph.
- `godot/Scripts/Boot/RomPicker.cs`: `TacticsSmoke` (only the captain's pad; 1-2-2; swap positions 0 and 2; Start; `MatchStarter` writes
  `$0530` = 1 and the characters at `$0532`/`$0536`; picture `e14h2-tactics.png`).

## Confirmed
- Japan 1's cards from the roster equal the T358 screen (number, HP, strength, letter, icon).

## Choices / open
- Faces are not drawn: the field shows the role (GK, DF, MF, FW) and the shirt number of each position. T358 draws the faces (sprites).
- The cards follow the positions (1 2 / 3 4 / 5 6 as T358's), showing the character playing there.
- The "1P" mark and the original's tactics state (02/07 state 5) are not here.
- At half time (E14.n) the same screen must write into the running match instead of the config.

## Tests
- dotnet: Core 604 / 5 skipped, Presentation 176 / 5, Content 66, Oracle 87 / 1, Audio 51; 0 failed.
- Godot smoke `-Play -Skip 3000 -Autoplay`: all KUNIO SMOKE lines ok (TACTICS, LOCKER ROOM included).
