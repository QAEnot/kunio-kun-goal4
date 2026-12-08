# E18.p notes: title screen as T358 01/0A

## Files
- `src/Game.Content/Packs/T358Title.cs` (new): the pack file `graphics/t358-title.bin`, kind `title-image`. It is the title's
  background as 256 × 240 NES colour indices, built from the T358 ROM (SHA-256 checked). The repository holds only:
  - the name table as runs, the attribute table and the four colours;
  - the blink rule `PressStartShown`.
- `src/Game.Content/Packs/PackManifest.cs`, `ContentPack.cs`, `ClassicPackBuilder.cs`, `docs/CONTENT_PACKS.md` §3.16: the new kind. It
  is loaded and checked (one per pack, a later pack replaces it) and goes into the presentation hash as `title-image 0 <length>`. The
  pack builder writes it with `--t358`.
- `godot/Scripts/Ui/Screens/TitleScreen.cs`, `TitleView.cs`, `godot/Scenes/Ui/Title.tscn` (new):
  - the picture (NES lines 8-231) and the blinking "Нажмите Старт!";
  - the ball, and the player who walks in and pushes it;
  - Start or A opens the main menu. Without a title image the view opens the main menu at once.
- `godot/Scripts/Ui/UiCanvas.cs`, `UiScreenView.cs`: `UiColors.TitleBlue` and `TitleRed` ($48, $49) carry the hack's exact
  (0, 112, 236) and (228, 0, 88). Mesen's $12 is (66, 64, 255).
- `godot/Scripts/Boot/RomPicker.cs`: "Play", a player's build and the flow smoke open the title.
- `godot/Scripts/Debug/FlowPilot.cs`: waits on the title until frame 150 (the player has arrived) before its shot and press.
- Tests: `tests/Nes.Oracle.Tests/T358TitleTests.cs`, `tests/Game.Content.Tests/T358TitleFileTests.cs`.
- The claim widened the scope to these files.

## Confirmed (T358Machine; Mednafen 0.9.48 snaps)
- 01/0A opens at frame 425 after Start at 350 (01/03 → 01/08 → 01/09 → 01/0A).
- Background:
  - table 0 with MMC3 R0 = 4, R1 = 6 and outer 0, so its 256 tiles are CHR $2000-$3FFF;
  - the name table is mostly runs of consecutive tiles (logo $04-$7F, credits $80-$D9, "Нажмите Старт!" $E1-$ED, the copyright
    $DB-$FF);
  - attributes give palette row 1 to the red word of the logo and row 2 from tile row 12 down.
- Colours (palette RAM → RGB through $401B) are blue (0, 112, 236), white, red (228, 0, 88) and black; the picture uses NES $12, $30,
  $15, $0F.
- `T358TitleTests.PictureIsTheHacksTitleFrameWithoutSprites`: the pack picture equals the emulator's frame 449 without sprites in all
  61 440 pixels.
- "Нажмите Старт!" (name table row 22) blinks: hidden in frames 0-4 after the screen opens, shown 5-7, then 12 hidden and 12 shown
  (`PressStartBlinksAsTheHack`, frames up to 700). The dotted rule below it stays.
- Objects:
  - the ball (object 12, type 1 frame 0) lies at (128, 164);
  - the player (object 0, type 0) appears at frame 34 at x 9, y 164;
  - every 3 frames he moves 3 or 4 px, frames 5, 0, 4, 0 for 6 frames each;
  - at frame 127 he pushes the ball: player x 117, 119, 120, 121, ball (129..133, 165);
  - from frame 136 everything stands (checked to frame 1400 without input).
- Client shot `flow-00-Title-p0` (frame ≥ 150) against Mednafen snap 3 (4 s after Start): equal within 8 per channel except
  "Нажмите Старт!" (298 px, the two shots are in different blink phases). The player, the ball, the logo and the credits are equal.

## Hypotheses / open
- The player's colours: `MenuKits[0]` with team 0, character 0, as the main menu's boy; equal to the snap.
- The hack's title music was not checked; the client plays the original's title tune (`MenuMusic.Title`), as the main menu did.
- B does nothing on the title. Whether the hack's title reacts to other buttons or has an attract mode after a long wait was not
  probed past frame 1400.
- E18.q (intro 01/01, 01/03) can reuse the same approach (a picture kind plus the monk sprite).

## Tests
- `Nes.Oracle.Tests` T358TitleTests: 2 of 2 (15 s).
- `Game.Content.Tests` filter T358Title|Pack: 34 of 34.
- Client build: 0 errors. `Test-GodotClient.ps1 -Pack scratchpad/pack18p -Shots …`: SMOKE OK, FLOW ok
  (Title > MainMenu > … > Results).
- The pack `scratchpad/pack18p` built with the new `graphics/t358-title.bin` (61 448 B); the gameplay hash is unchanged
  (e65c4519…).
