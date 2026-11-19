# E4.4.d notes

## Files
- `godot/Scripts/Debug/DebugFrameSource.cs` (+ `.uid`): the RAM debug view (field, players, ball with shadow and
  height, score and step in a 3×5 font).
- `godot/Scripts/Loop/MatchRunner.cs`: uses `DebugFrameSource`; the loop now takes Godot's frame `delta` instead of
  `Time.GetTicksUsec` (same measured time when playing, exactly 1/fps under `--write-movie`, so recordings run at the
  right speed); smoke duration from `--smoke-seconds`.
- `godot/Scripts/Boot/RomPicker.cs`: `--smoke-seconds <n>`.
- `godot/Scenes/Match.tscn`: status label moved to the bottom edge (it covered the score).

## Decisions
- Done before E4.4.c (card dependency): both are mine and touch `MatchRunner` one after the other; the debug view
  does not need input. E4.4.c keeps the zero pads until it lands.
- Team colour by `x & 1` (Core: `ram[0x530 + (x & 1)]`), goalkeepers (objects $0A/$0B) brighter; positions as Core
  stores them (`$0314/$0327`, `$034D/$0360`, `$0386/$0399`, camera `$EC..$EF`, score `$052E/$052F`).

## Verification
- Headless smoke: `KUNIO SMOKE CLOCK frames=6010`, `KUNIO SMOKE OK`, `KUNIO SMOKE MATCH steps=60 rate=20.0/s`, exit 0.
- Windowed run with a viewport capture (temporary diagnostics, not committed): the 256×240 buffer shows 12 players,
  the ball and the score; the window shows it scaled ×3 with keep-aspect bars and the status label.
- Video (Godot Movie Maker, `--write-movie --fixed-fps 60 --resolution 1024x720`, 30 s from capture
  `a5-field-a-232e7de4`): 1802 frames, 601 logic steps, 0 dropped frames; frames checked by eye: players and ball
  move, goalkeeper by the ball at step 500. Stored in `artifacts/video/` (git-ignored, not committed).
- Not verified: play in the editor by hand (F5); plausibility of movement beyond looking at extracted frames.

## Handoff
- E4.4.c: input in `MatchRunner` (`_pads`).
- E4.3.n: an `IFrameSource` from the PPU frames replaces this view (keep it as a debug toggle).
- Recording command for later prototypes: `Godot4/Godot_v4.7.2-stable_mono_win64_console.exe --path godot
  --write-movie <file>.avi --fixed-fps 60 --resolution 1024x720 -- --smoke-rom <rom> --smoke-capture <start.txt>
  --smoke-seconds <n>` (the resolution must equal the viewport size 1024×720, or Movie Maker stretches the picture).
