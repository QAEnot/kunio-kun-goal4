# E4.4.c notes

## Files
- `godot/Scripts/Input/PadBits.cs`, `PadBindings.cs`, `PadReader.cs` (+ `.uid`).
- `godot/Scripts/Loop/MatchRunner.cs`: `PadReader.Sample()` every rendered frame, `Read(pads)` right before each
  `match.Step`; smoke input check.
- `godot/Scripts/Boot/KunioSession.cs` (`SmokeInput`), `godot/Scripts/Boot/RomPicker.cs` (`--smoke-input`): added to
  the scope (the smoke flags live there).

## Decisions
- **Physical keys** (`Input.IsPhysicalKeyPressed`): the bindings follow key positions, so they work with any keyboard
  layout (Russian included).
- **Select = Shift**: Godot's `Key` has no separate right Shift code (left/right is a key location); either Shift is
  pad 0's Select. Noted as a deviation from the card's `RightShift`.
- **Joypad slots by connection order** (`pad<n>.joypad` = n-th connected joypad, −1 = none); A = A, B = B or X,
  Select = Back, Start = Start, D-pad or left stick (threshold 0.5).
- **Settings**: defaults are written to `user://settings.cfg` section `input` on first run, so they can be edited;
  other sections are kept (load → change section → save).
- **Opposite directions** (Up+Down, Left+Right) are passed through unchanged: the console's pad cannot produce them,
  but a keyboard can; the game code decides what they do (not checked what it does).
- `TapBuffer` (default off = like the NES) latches presses seen in any frame since the previous poll; there is no
  settings key for it yet (E4.7 settings).

## Verification
- Headless smoke without input: `KUNIO SMOKE MATCH steps=60 rate=20.0/s`, exit 0 (unchanged).
- `--smoke-input` (synthetic physical Right key event through `Input.ParseInputEvent`, the real event path): pad 0's
  object 0 moves x 500 → 630 with Right in 60/60 polls, exit 0.
- Cross-check in Core (temporary test, not committed), same capture, 60 steps: no input 500 → 465, Right 500 → 630
  (same value as the client), Left 500 → 369.
- Not verified: real keyboard and gamepads by hand (no display or devices for the agent); `TapBuffer` on.

## Handoff
- E4.7: settings UI for bindings and `TapBuffer`.
- Pad 3 Select freezes the game (07:CEA0 debug freeze, ported in Core): pad 3 has no keyboard default, so only a
  fourth joypad can trigger it.
