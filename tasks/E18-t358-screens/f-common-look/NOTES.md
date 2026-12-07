# E18.f notes: common look of the menus

## Files
- `godot/Scripts/Ui/UiCanvas.cs`:
  - `UiColors.Background` is now index `$40`, the first index past the NES colours. It maps to RGB (24, 60, 92) (`UiColors.BackgroundRgb`).
  - New `UiObject`: a hack object with type, frame, position, team and character.
  - New `UiCanvas.Objects`, `Sprites`, `Side`; `Clear` empties the objects.
  - New `UiCanvas.Marker(x, y[, side])`: the marker "1"/"2" in the font cell left of a value, or the old ▶ when the pack has no menu objects.
- `godot/Scripts/Ui/MenuSprites.cs` (new): draws `UiObject`s over the RGB picture with `T358SpriteImage.ObjectFrame`/`ObjectTile`, placed as the hack places menu objects (mirrored: x = X − dx − 8, y = Y + dy, bit 6 toggled; first piece on top).
- `godot/Scripts/Ui/UiScreenView.cs`: maps index `$40` through the extra colour table of `NesPalette.ToRgb`; creates `MenuSprites` from `KunioSession.SpriteImage` and draws the objects after the palette pass.
- `godot/Scripts/Ui/UiScreen.cs`: `MarkerSide` (lowest steering pad & 1: pad 0 is the left side, pad 1 the right, `LockerRoomView.Captains`); `Render` sets `canvas.Side`.
- `godot/Scripts/Ui/UiElements.cs`: option rows, grids and toggles draw the marker left of the chosen value instead of the dotted underline.
- Screens (one line each, outside the card's scope but required by its steps 3 and 4):
  - START hints removed: `MainMenuScreen`, `TeamSelectScreen`, `MatchSettingsScreen`, `WeatherScreen`. The text keys stay in `data/text/*.json`.
  - Cursor ▶ → marker:
    - `LockerRoomScreen`, `MusicScreen`, `TeamSelectScreen` (the list cursor of each side, with that side's marker);
    - `TacticsScreen`: the yes/no questions, the formation while that stage is active, the card and the plan;
    - `MatchSettingsScreen`: the half-time row. Its digit underline stays while editing.
  - Not changed: the ▶ inside texts (team select tabs, "Автобан? ▶Нет") and the dim formation ▶ outside its stage. Their screen leaves (E18.h, E18.l) decide.

## Confirmed
- The marker record (bank `$29`, type 5 frame 0/1) is one piece, tile `$80`/`$82`, attribute `$50`, dx = dy = −8. So the object at (cell x, cell y + 8) puts the piece exactly in the font cell.
- On the client main menu the marker's 7×7 pixels equal T358's capture `menus-04-0281-row1` pixel for pixel. Its gap to the value is the same as in T358 (marker glyph x 97..103, value from x 104).
- **Kit colours (open point of E18.d, solved)**: they are stored as-is in bank `$1B`. The note "not stored as-is" was wrong: I had searched for 12 bytes in a row, but the shirt and the shorts are separate 6-byte blocks.
  - Shirt k: pointer 1A:`$8BF0`/`$8CF0`[k] → 6 bytes (light, dark RGB), at `$AA10 + 16k`.
  - Shorts k: pointer 1A:`$8C60`/`$8D60`[k] → 6 bytes, at `$AA16 + 16k`.
  - On the menus the kit bytes are `$07AC` = `$00` and `$07AD` = `$3A`. Shirt A + shorts 3 = 34C0DD 14A0BD / 004040 003030, the colours the hack writes at 1A:`$8065` on 02/84 (emulator probe, colour writes `$401B`).
  - The menus fade through 1A:`$8065` too (the colours scaled from black).
  - Adding the kits to the pack is E18.e. Until then `MenuSprites` leaves slots 3-6 black; the markers do not use them.

## Hypotheses
- A piece with its own colour row (attribute low nibble ≠ 0, e.g. the arrow frame 2 at `$51`) takes in the hack that row's object colours. `MenuSprites` colours every piece with its object's own row. This is the same for the markers (slots 1-2 only); figures with kits need a check in their leaves.

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 errors, 0 warnings.
- `Test-GodotClient.ps1 -Shots` with a pack freshly built from both ROMs (in a scratch folder; the developer's pack was not touched): `KUNIO SMOKE FLOW ok: 0-6`, every screen visited.
- Shots checked: main menu, team select, settings, locker room, music, tactics. Navy background; marker "1" on each focused row; no START line.

## Handoff
- The developer's local pack (`artifacts/packs/classic`) must be rebuilt (`Kunio.PackBuilder ... --t358 <T358 ROM>`) for the markers. With the old pack the screens show the old ▶ (no underline).
- E18.e: kits in the image (`T358SpriteImage`), slots 3-6 in `MenuSprites`.
- Screen leaves: draw figures with `canvas.Objects.Add(new UiObject(...))` and the cursor with `canvas.Marker`.
