# E25.b notes

## Files
- `godot/Scripts/Input/PadReader.cs`: `MenuKeys` + `MenuKeyMap` (arrows, Enter = Start, Space = A, Backspace = B; developer
  2026-12-15: Backspace, Esc stays the settings key), OR-ed into pad 0 for keys no pad has bound; stick hysteresis
  (on at 0.5, off below 0.3).
- `godot/Scripts/Ui/UiScreenView.cs`: every UI screen's reader has `MenuKeys` (the match readers do not).

## Hypotheses
- "Turbo" gamepads: the stick/d-pad axis hovering around 0.5 toggled the direction each frame. If the developer's pad
  still chatters, it bounces on the d-pad buttons themselves: then a debounce (a release held 2 frames) is next.

## Tests
- Client build ok; client smoke by `task.py finish` (physical keys are not driven by the smoke).
