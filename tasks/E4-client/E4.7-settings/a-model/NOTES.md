# E4.7.a notes

## Files
- `godot/Scripts/Settings/ClientSettings.cs` (+ `.uid`): options with defaults (windowed 1024×720, integer scaling
  on, aspect 8:7, nearest filter, VSync on, FPS cap 0, sprite limit on, master volume 80, tap buffer off) and
  `Validate()` (clamps; returns whether anything changed). Plain C#, no Godot types.
- `godot/Scripts/Settings/SettingsStore.cs` (+ `.uid`): `Load()` / `Save()` in `user://settings.cfg`, sections
  `video`, `audio` (`master_volume` only), `gameplay`; all other sections and keys are kept.
- `godot/Scripts/Boot/RomPicker.cs`: smoke round trip (`KUNIO SMOKE SETTINGS ok`); added to the scope.

## Decisions
- Enum values stored as readable names (`window_mode = "borderless"`, `aspect = "nes8x7"`, `filter = "linear"`), so a
  hand-edited file stays understandable; unknown names fall back to the default.
- `tap_buffer` (section `gameplay`) added here: E4.4.c's `PadReader.TapBuffer` had no settings key.
- Enum `ScreenFilter` (not `TextureFilter`: that name clashes with Godot's `CanvasItem.TextureFilter`).

## Verification
- Headless smoke: `KUNIO SMOKE SETTINGS ok` (modified settings saved to a temporary file holding a foreign `rom`
  section and an unknown `video` key, loaded back equal; both foreign entries kept; `Validate` clamps width 10 → 256,
  FPS cap 75 → 0, volume 300 → 100; a missing file gives the defaults), `KUNIO SMOKE OK`, exit 0.
- Note: the first `--import` of a fresh worktree once hung (no Godot process left afterwards); run with a timeout.

## Handoff
- E4.7.b: apply the video options; set `PadReader.TapBuffer` from `ClientSettings.TapBuffer` in `MatchRunner`.
- E4.6.c: the `audio` section's other keys are yours; `master_volume` is read here.
- E4.7.c: the Options screen edits `ClientSettings` and saves through `SettingsStore`.
