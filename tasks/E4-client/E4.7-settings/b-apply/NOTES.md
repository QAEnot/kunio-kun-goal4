# E4.7.b notes

## Files
- `src/Game.Presentation/Ppu/PpuState.cs`: `SpriteLimit` (default true).
- `src/Game.Presentation/Ppu/SpriteRenderer.cs`: `Evaluate` stops at 8 sprites per line only when `SpriteLimit` is on
  (otherwise at most the 64 OAM entries). No other renderer change.
- `tests/Game.Presentation.Tests/Ppu/SpriteLimitTests.cs`: default on; 10 sprites on one line → the first 8 in OAM
  order with the limit, all 10 (lines 11 and 18) without.
- `godot/Scripts/Settings/VideoApplier.cs` (+ `.uid`): `ApplyWindow` (window mode/size, VSync, `Engine.MaxFps`, black
  clear colour), `ApplyScreen` (filter, picture rectangle), `Attach` (both, and the layout again on every viewport
  resize), `Layout` (pure integer maths), `Smoke`.
- `godot/Scripts/Loop/MatchRunner.cs`: loads the settings once; `VideoApplier.Attach` on the screen; `PadReader.TapBuffer`
  from the settings (E4.7.a handoff); `SpriteLimit` on the PPU; the master volume from the same settings object.
- Scope added (coordinator): `godot/Scripts/Video/PpuFrameSource.cs` (one accessor `Ppu` for the presentation's
  `PpuState`), `godot/Scripts/Boot/RomPicker.cs` (window options applied at boot; `VideoApplier.Smoke()` in the smoke run).

## Decisions
- Window modes: `Fullscreen` = Godot `ExclusiveFullscreen` (cheapest on weak PCs), `Borderless` = Godot `Fullscreen`
  (non-exclusive, a borderless window over the screen). `Windowed` sets the size and centres the window.
- Integer scaling: largest k ≥ 1 with 256·k (8:7: round(256·k·8/7)) × 240·k inside the window, centred; if even k = 1
  does not fit, the fitted size. Without integer scaling: the largest rectangle with the picture aspect (8:7 pixels:
  2048:1680). Letterbox = the black default clear colour.
- The layout is computed by `VideoApplier`, not by `TextureRect.StretchMode` (KeepAspectCentered cannot do integer
  factors or 8:7 pixels); the TextureRect is set to Scale with explicit position and size.

## Verification
- `dotnet test tests/Game.Presentation.Tests -c Release`: 116 passed, 5 skipped (4 screenshot generators without
  KUNIO_SCREENSHOTS, MesenPaletteTests without `artifacts/` in a worktree); `MesenFrameTests` ran and stayed
  pixel-identical with the limit on; `SpriteLimitTests` 3/3.
- `./scripts/Test-GodotClient.ps1`: `KUNIO SMOKE VIDEO ok` (5 layout cases: 1024×720 8:7 → 878×720 at x 73;
  square → 768×720; 1920×1080 8:7 k=4 → 1170×960 at (375, 60); non-integer 1920×1080 8:7 → 1317×1080; 200×200 →
  fitted 200×188), `KUNIO SMOKE OK`, exit 0.
- With `-Capture research/traces/a5-field-a-232e7de4.csv.start.txt`: match scene with the settings applied, 3.02 s,
  PPU nonblack 49841 / 8 colours, input OK, exit 0.

## Not verified
- No windowed run: headless has no window, so window mode/size, VSync, exclusive fullscreen and the resize handler
  were not seen on screen; the sprite-limit option was not toggled in the running client. To check by hand: edit
  `user://settings.cfg` (`video` section) and start the client.

## Handoff
- E4.7.c: after editing the settings, call `VideoApplier.ApplyWindow` and `ApplyScreen` (the match runner's screen),
  set `PpuFrameSource.Ppu.SpriteLimit` and `PadReader.TapBuffer`; `Attach` subscribes to resizes once per screen.
