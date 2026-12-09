# E22.h notes

## Confirmed (ROM, bank 05 listing)
- The original's menus decode the press in 05:817E into ram $05CD: Start 1, Select 2, A 3, B 4, a direction 5-8
  (05:81D3 clamps to 5). 05:83F4 jumps through the table 05:83F7 (`JSR C053`):
  - 1 Start → 05:8403 `LDA #$33 / JSR C002` (choose),
  - 3 A → 05:840E `LDA #$33` (choose),
  - 4 B → 05:843D `LDA #$34` (back),
  - 5 direction → 05:844A `LDA #$32` (cursor), then the cursor moves (81DD),
  - 0 and 2 (Select): no sound.
- The same three sounds are requested by every menu of bank 05 ($32 19 times, $33 29, $34 18; e.g. 05:9268 $34 for a
  disabled item, 05:9272 $33 for a chosen one — the half-time menu, ClassicHalfTimeMenu).
- With the classic pack's sound image (T358's) the three play: APU channel writes in the first 10 frames $32: 11,
  $33: 16, $34: 30.

## Files
- `godot/Scripts/Ui/UiScreen.cs`: `MoveSound/ChooseSound/CancelSound`, event `Sound`: one sound per press of a steering
  pad, by button as the original (A/Start $33, else B $34, else a direction $32, also on repeats); raised before
  `Handle`, so the screens with their own input (team select, draft, locker room...) sound the same.
- `godot/Scripts/Ui/UiScreenView.cs`: every view plays its screen's sounds through MenuMusic.
- `godot/Scripts/Audio/MenuMusic.cs`: `Effect` (the request on the menu driver's RAM, the tune goes on), `Effects`
  count, `Probe` for the smoke.
- `godot/Scripts/Boot/RomPicker.cs` (outside the card's scope, the UI smoke lives there): the UI demo's 17 presses give
  exactly 11×$32, $33, $34, $34, $33×3; each sound writes the APU.

## Hypotheses / not checked
- The refusal sound ($34 on a disabled item, 05:9268) is not played by the new screens (they sound by button only).
- Listening by ear was not possible here (headless); the APU writes prove the effect runs.
- The lobby's and boot's native Godot buttons (Leave, Настройки матча) have no sound.

## Tests
- Client smoke (Test-GodotClient.ps1): `KUNIO SMOKE UI ok (sounds 17, APU writes 32:11,33:16,34:30)`, SMOKE OK.
