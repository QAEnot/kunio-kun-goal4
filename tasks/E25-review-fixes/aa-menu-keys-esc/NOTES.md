# E25.aa notes

## Developer 2026-12-16
"Управление меню должно всегда быть": arrows, Enter = Start, Esc = B, Space = A besides the game bindings; a button is rebound by focusing its
row and pressing the key; a reset of the controls clickable by mouse. Answers: F1 opens the settings anywhere (menus and match), Esc still in the
match; on a button row Up/Down arrows move (they come back to a button by the reset only).

## Files
- `godot/Scripts/Input/PadReader.cs`: menu B = Escape (was Backspace); `Steering` (the screen's `Owners`): a menu key bound on pad 1-3 stays
  that pad's only while the pad steers the screen, else it is pad 0's menu key (E25.x kept it on pads 1-3 everywhere).
- `godot/Scripts/Ui/UiScreenView.cs`: sets `Steering` each frame; ignores what is held when pad reading resumes (Esc/Enter that ended a text
  edit on the join screen no longer acts as B/Start); `MenuShown` (a visible menu view, not the overlay); mouse: `_GuiInput` maps the
  pointer to the canvas pixel and calls `UiScreen.Pointer` (children ignore the mouse).
- `godot/Scripts/Ui/UiScreen.cs`: `Pointer(x, y, click)` (default none), `PlaySound`.
- `godot/Scripts/Ui/Screens/SettingsMenuScreen.cs`: no waiting mode (`Rebinding`, the prompt box removed); `FocusedButton`, `Press(Key)`,
  `PressJoypad(slot)`, `Reserved` (Up, Down, Esc, F1); A on the gamepad row clears it; reset row "Сбросить управление" (`ResetControls`);
  `BindingsChanged` (saved at once, pads read again); hint under the rows; mouse: hover focuses, click chooses (a value row steps, wraps).
- `godot/Scripts/Settings/OptionsScreen.cs`: `Feed` takes key presses (not echoes, not Ctrl/Alt/Meta chords such as Ctrl+R) and gamepad
  buttons; Esc leaves the page as before and masks itself for the pads.
- `godot/Scripts/Boot/SettingsOverlay.cs`: F1 anywhere; Esc only when no menu screen is shown.
- `godot/Scripts/Input/RebindDialog.cs` removed (unused since E22.e).
- `data/text/{ru,en}.json`: reset row, hint lines; `settings.rebind`, `settings.rebind_cancel` removed.
- Smoke: `RomPicker.OptionsSmoke` (direct rebind, reserved keys, Ctrl+R, release, gamepad clear, mouse hover/click on the reset, Esc back);
  `FlowPilot` opens the settings with F1 on the main menu (Esc closes; the match keeps Esc) and sends key releases.

## Hypotheses / open
- Esc on the settings page leaves the page at once (as before), not one row up as B does elsewhere.
- In the network rooms' menu screens Esc is B; leaving the room: F1 → "Покинуть комнату", or Ctrl+R.
- The mouse works on the settings screen only; other menus can override `UiScreen.Pointer` later.

## Tests
- Client build ok; client smoke by `task.py finish` (physical keys and the mouse are not driven by the real input; the smoke calls `Feed`
  and `Pointer`).
