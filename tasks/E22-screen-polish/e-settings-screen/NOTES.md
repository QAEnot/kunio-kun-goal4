# E22.e notes

## Files
- `godot/Scripts/Ui/Screens/SettingsMenuScreen.cs` (new): the settings in the UI kit, two pages.
  - Main: Язык, Окно, Размер окна (presets 1024x720 ... 3840x2160 plus a hand-set size), Масштаб, Экран
    (16:9 / 4:3 / Всё окно), Пиксели 4:3 (8:7 / 1:1), Фильтр, V-Sync, Предел FPS, Спрайты, Громкость (0-100 by 5),
    Буфер нажатий, Суперудары, Управление, Назад.
  - Controls: Пульт 1-4, its eight buttons (key names), Геймпад, По умолчанию, Назад. A on a button waits for a key
    or a gamepad button; a framed prompt over the bottom rows; Escape cancels.
  - T358's cheerleader (type 7, block $35, the music screen's 100-frame dance) at (224, 168).
- `godot/Scripts/Settings/OptionsScreen.cs`: now a `UiScreenView` hosting it (same scene, ScenePath, BootScene).
  Window settings apply at once, the language relabels at once; saved when the screen is left (Назад, B on the
  first row, Escape). Rebinding takes the next key or joypad press (`Feed`, `RebindDialog.Interpret`); after it
  the pads are re-read so the new key does not act at once.
- `godot/Scripts/Ui/UiElements.cs`: `UiValueRow` (label + current value), `UiActionRow` (an action, optional value).
- `godot/Scripts/Ui/UiScreen.cs`: `Muted` (pads only reach Handle, no sound) for the rebind wait.
- `godot/Scripts/Ui/UiScreenView.cs`: `ReloadPads()`.
- `godot/Scripts/Boot/RomPicker.cs` (outside the card's scope: the OPTIONS smoke lives there): the smoke drives the
  screen with pad presses.
- `data/text/ru.json`, `en.json`: `settings.*` (short values for the 8 px font); 29 texts of the old Godot screen
  removed (unused).

## Settings file
- Unchanged: the same `ClientSettings` fields and `PadBindings` keys.

## Not done / hypotheses
- `RebindDialog` (the Godot panel) stays in the code for `Interpret`, but no screen shows it any more.
- The window size offers presets only (no free width/height entry as the old spin boxes had); a hand-edited size is
  kept and offered.
- Esc from anywhere (pause, netplay) is E22.f.

## Tests
- Client smoke: `KUNIO SMOKE OPTIONS ok` (language ru relabels; every row changed by the pads; controls page: key
  moved from pad 1 A to pad 2 B, Escape cancels, release waits, K assigned; Назад back to the main page; Escape
  leaves), SMOKE OK.
- Game.Content.Tests FontTests|TextTests 12/12.
- Screenshots (smoke, KUNIO_SCREENSHOTS): e22e-settings.png, e22e-settings-rebind.png, e22e-settings-controls.png.
