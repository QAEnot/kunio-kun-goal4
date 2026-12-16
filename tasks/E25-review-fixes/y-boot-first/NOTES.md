# E25.y notes: the boot menu first, no title screen

Developer 2026-12-16: the first screen is the menu Играть / Сетевая игра / Настройки; Играть: the intro (logo, the monk's story page),
then the main menu; the title screen with the black bars is removed.

## Files
- `godot/Scripts/Boot/RomPicker.cs`: no jump to the intro after the pack loads (was release builds only, E14.g; the team editor's
  jump stays); the cursor goes to Играть (`BootMenuScreen.Select`), before it stayed on Настройки because Играть was disabled until the
  pack loaded. The smoke runs once per process (`s_smoked`); back on the boot scene after it (the flow smoke's Ctrl+R) the smoke's data
  stays and the menu is shown. `BootMenu` exposes the view for the pilot.
- `godot/Scripts/Boot/BootMenuScreen.cs`: `Select(Item)`.
- `godot/Scripts/Ui/Screens/IntroView.cs`: the end of the intro (or no intro image) opens `MainMenuView`.
- Deleted `TitleView.cs`, `TitleScreen.cs` (+ `.uid`), `Scenes/Ui/Title.tscn`. The pack's title image and `T358Title` /
  `T358Intro.TitleDim` (Game.Content, with their tests) stay as data; `UiColors.TitleBlue/TitleRed` stay (palette slots).
- `godot/Scripts/Boot/ResetKey.cs`: Ctrl+R opens the boot scene (the pack is loaded again there, as after Настройки or the network menu).
- `godot/Scripts/Debug/FlowPilot.cs`: presses A on the boot menu; a reset must open the boot scene.
- `docs/DECISIONS.md`: the decision line; the Ctrl+R line says the first screen.

## Not changed
- The boot menu plays no music (as before); the title tune now plays from the main menu on (it did there already).
- The intro's fade-out ends on black, then the main menu appears (the title's fade-in, E18.q, went with the title).

## Tests
- Client build: 0 warnings, 0 errors.
- Headless smoke `--smoke-pack artifacts/packs/classic --smoke-flow --smoke-reset --smoke-esc`: exit 0, `KUNIO SMOKE FLOW ok ...
  resets=menu,match esc=menu,match; screens Intro > MainMenu > TeamSelect > Boot > Intro > MainMenu > ... > Results`.
