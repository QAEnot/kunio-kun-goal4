# E11.e notes: client screen setting (4:3 / 16:9)

## Files
- `godot/Scripts/Settings/ClientSettings.cs`: `ScreenFormat { Classic, Wide }`, `Screen` (default Wide), validated.
- `godot/Scripts/Settings/SettingsStore.cs`: `video/screen = "classic" | "wide"`.
- `godot/Scripts/Settings/OptionsScreen.cs`: the "Screen" row (16:9 wide field / 4:3 original window). The old
  "Aspect" row is now "Pixel shape (4:3)". The sprite-limit text says it affects only the menus.
- `godot/Scripts/Settings/VideoApplier.cs`: `Picture(settings)`; `Layout` for any picture size; the layout takes
  the texture size; 8:7 pixels only for the 256-wide picture. Smoke cases for 416 × 234.
- `godot/Scripts/Video/PpuFrameSource.cs`: optional `ClassicViewRule` view. It sets the field, sprite layers and
  the rule, queues `ModernView` frames and exposes `Width/Height`.
- `godot/Scripts/Video/NesPalette.cs`: any frame size.
- `godot/Scripts/Loop/MatchRunner.cs`: the texture takes the view's size; the rule comes from the setting at match
  start; `KUNIO SMOKE PPU … size=WxH`.
- `godot/Scripts/Boot/KunioSession.cs`, `RomPicker.cs`: `--smoke-screen classic|wide`; settings and options
  smokes cover the new setting.
- `godot/Scripts/Debug/DebugFrameSource.cs`: keeps 256 × 240.
- `scripts/Test-GodotClient.ps1`: `-Screen classic|wide`, frame size checked.

## Decisions
- **16:9 has square pixels.** 416 × 234 is exactly 16:9 only with square pixels. The 8:7 setting stays for 4:3.
- **The setting is read when a match starts.** It is the match's visibility rule (E11.g), so it is not switched in
  the middle of a match. The Options screen saves it at once; the next match uses it.
- Without a palette (ROM mode without a pack) the RAM debug view stays 256 × 240.
- The sprite-limit option now affects only the console frames (menus, score screens); the field view has no
  limit and no flicker.

## Tests
- `./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay -Screen wide`: `size=416x234`, nonblack 86 764,
  8 colours, 58 steps in 3 s, audio underruns 0.
- `… -Screen classic`: `size=256x240`, nonblack 49 319, 6 colours, 59 steps, underruns 0.
- `… -Capture research/traces/a5-field-a-232e7de4.csv.start.txt -Screen wide`: input check OK (Right in 59/59
  polls, x 496 → 622), `size=416x234`, 86 663 nonblack, 8 colours.
- The settings and options smokes pass with `Screen` (round trip, control change).
- `dotnet test Kunio.sln -c Release`: Core 519, Presentation 154, Oracle 82, Content 39, Audio 51; 0 failed.
- Headless runs report 3-6 dropped frames at start in both formats (startup); E11.f measures the real frame time.

## Hypotheses / open
- Not checked by eye in the real window yet (the developer's check).
- Frame cost of the modern view (field render per pixel through `ReadChr`): E11.f.

## Handoff
E11.f: frame-time budget in the heaviest scenes, real window, both formats.
