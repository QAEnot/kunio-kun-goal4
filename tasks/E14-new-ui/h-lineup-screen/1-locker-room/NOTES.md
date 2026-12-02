# E14.h.1 notes

## Files changed
- `godot/Scripts/Ui/Screens/LockerRoomScreen.cs` (new): the screen; cursor places 05:90EE and moves 05:90D2 (up, down, left, right);
  A/Start on an enabled item raises `Chosen`; B puts the cursor on В игру; only the captain's pad steers.
- `godot/Scripts/Ui/Screens/LockerRoomView.cs`, `godot/Scenes/Ui/LockerRoom.tscn` (new): captains in turn (`Captains`: the left/host
  team on pad 0, then the right team on pad 1, humans only); after the last В игру the match scene opens.
- `godot/Scripts/Loop/MatchRunner.cs`: after the versus screen the locker room opens when a team has humans.
- `godot/Scripts/Ui/UiCanvas.cs`: `Fill`, `Frame`. `data/text/{ru,en}.json`: `locker.*`.
- `godot/Scripts/Boot/RomPicker.cs`: `LockerRoomSmoke` (moves, owner pad, disabled item, B, В игру, captains' order; picture
  `e14h1-locker-room.png`).

## Confirmed
- Layout and rules from T358's 02/84 and the original's tables (../NOTES.md).

## Choices
- The team's name is shown under the half (T358 does not; two captains share the screen).
- The board is drawn with rectangles (T358 has a picture).
- Тактика, Погода, Музыка are disabled until E14.h.2, E14.h.4, E14.h.5.
- The cursor starts on Тактика (cursor 0, as T358's run).

## Tests
- dotnet: Core 602 / 5 skipped, Presentation 176 / 5, Content 52, Oracle 87 / 1, Audio 51; 0 failed.
- Godot smoke `-Play -Skip 3000 -Autoplay`: all KUNIO SMOKE lines ok, LOCKER ROOM included.
