# E4.7.c notes

## Files
- `godot/Scenes/Options.tscn`: root Control with `OptionsScreen`.
- `godot/Scripts/Settings/OptionsScreen.cs` (+ `.uid`): tabs Video / Audio / Controls built in code (default theme).
  Video: window mode, size, integer scaling, aspect, filter, VSync, FPS cap, sprite limit. Audio: master volume.
  Controls: 4 × 8 grid of key cells (pad × A B Select Start Up Down Left Right), a gamepad cell per pad,
  "Default controls", the tap buffer. Window, size, VSync and FPS cap apply at once (`VideoApplier.ApplyWindow`);
  everything is saved on Back or Escape (`SettingsStore`, `PadBindings.Save`), then the boot screen returns.
- `godot/Scripts/Input/RebindDialog.cs` (+ `.uid`): overlay that takes the next key press (stored by physical code,
  what `PadReader` checks) or gamepad button press; Escape cancels; releases and echoes keep it waiting.
- `godot/Scenes/Boot.tscn`, `godot/Scripts/Boot/RomPicker.cs`: "Options…" button; `OptionsSmoke` in the smoke run.

## Decisions
- A key bound to another cell moves (one key drives one button); a gamepad is assigned to one pad only.
- Gamepad buttons are not remapped per button: `PadReader`'s joypad layout is fixed (A, B/X, Back, Start, D-pad/stick)
  and `PadBindings` stores only the joypad slot per pad. Pressing a gamepad button in the prompt assigns that gamepad
  to the pad. Per-button gamepad mapping needs `PadBindings`/`PadReader` changes (handoff).
- Master volume, layout, filter, sprite limit and tap buffer take effect when the next match starts (the match scene
  applies them; there is no options screen during a match yet).

## Verification
- `./scripts/Test-GodotClient.ps1`: `KUNIO SMOKE OPTIONS ok` (scene built; all 11 settings changed through their
  controls and read back; rebind: key moved from pad 1 A to pad 2 B, Escape left pad 3 Up unchanged, a key release
  kept the prompt open, then K assigned to pad 4 Right; in memory only, nothing saved), `KUNIO SMOKE OK`, exit 0; no
  ERROR/WARNING lines in the full Godot output.
- Rendered once in a window (Movie Maker, 5 frames): the Video tab shows all eight rows and Back (looked at).

## Not verified
- Not clicked through by hand: the Audio and Controls tabs were not looked at, real key and gamepad presses in the
  prompt, Back/Escape, persistence over a restart, window mode switching on screen. To do by the developer: open
  Options, change each option, Back, restart, check the values.

## Handoff
- Per-button gamepad remapping: add a joypad button per pad/bit to `PadBindings` (+ `PadReader.Current`), then a
  joypad press in `RebindDialog` can store the button instead of the slot.
- An in-match options/pause screen would reuse `OptionsScreen`'s controls and call `VideoApplier.ApplyScreen`,
  `PpuFrameSource.Ppu.SpriteLimit`, `PadReader.TapBuffer`, `ApuPlayer` volume.
