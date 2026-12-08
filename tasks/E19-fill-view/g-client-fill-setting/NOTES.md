# E19.g notes: client fill setting, scale rule, canvas that follows the window

## Files
- `godot/Scripts/Settings/ClientSettings.cs`: `ScreenFormat.Fill` (stored as `video/screen = "fill"` by the existing
  name rule of `SettingsStore`).
- `godot/Scripts/Settings/OptionsScreen.cs`: third value of the Screen row. Texts `options.screen.fill` in
  `data/text/en.json` ("Fill the window") and `ru.json` ("Во всё окно").
- `godot/Scripts/Settings/VideoApplier.cs`:
  - `FillScale(W, H)` → (k, canvas, x, y, width, height);
  - `FillMeta`: a `TextureRect` with this meta is placed by `FillScale`;
  - `Picture` is 416 × 234 for Fill;
  - smoke cases for the 13 windows of E19.a §3 and one window below 416 × 234.
- `godot/Scripts/Video/PpuFrameSource.cs`:
  - `SetCanvas(w, h)` can be called from any thread;
  - each frame is composed at the canvas size of that moment and keeps its own size;
  - `TryTake(ref indices, …)` grows the buffer when needed;
  - `TakenWidth/TakenHeight/TakenContent` describe the frame taken last.
- `godot/Scripts/Loop/MatchRunner.cs`:
  - Fill setting → `ClassicViewRule.Fill`, written into `KunioSession.Config` as well;
  - the HUD is used for Fill as for Wide;
  - every host frame `FollowWindow()` sets the canvas for the window;
  - a frame of a new size gets new buffers and texture, and the layout is applied again;
  - frame pixels are painted black outside `TakenContent`.
- `godot/Scripts/Boot/RomPicker.cs`, `KunioSession.cs`: `--smoke-screen fill`, `--smoke-window WxH,WxH,…`.
- `scripts/Test-GodotClient.ps1`: `-Screen fill` checks the canvases.
- Outside `scope:`, both small:
  - `src/Game.Presentation/Modern/ModernView.cs`: `FillContent(presentation, cw, ch)`, the rectangle `Compose` draws. The field
    test of `Compose` was moved into a helper that both use.
  - `godot/Scripts/Ui/Screens/MatchConfigs.cs`: `With(…, viewRule:)`.

## Decisions
- **The frame is painted by geometry, not by index `0xFF`.** `0xFF` is also a real colour: the last slot of the T358 players'
  row 11 (`SpritePalettes`, indices 0x40-0xFF). `ModernView.FillContent` gives the drawn rectangle:
  - field frames: the column;
  - screens without a field: the 256 × 234 pillarbox.

  The client clears everything outside it. E19.h can draw art there by the same rectangle.
- **The canvas is chosen per host frame** from the viewport size, so a resize takes effect on the next composed frame.
  Frames already queued keep their old size. The texture is rebuilt when a frame of a new size is shown.
- **Fill is always integer-scaled** (design §2): `FillScale` ignores the "integer scaling" and 8:7 options. Below
  416 × 234 the 416 × 234 canvas is fitted fractionally. The overflow of ceil(W/k)·k is centred and cropped (x, y ≤ 0).
- **A held match** (half time) keeps the rule it started with: `_fill` follows `_match.ViewRule`, not the setting.
- **The rule goes into the match config** (`MatchConfigs.With(viewRule:)`) when the match scene opens, so netplay
  (E5) can share it. Core still gets the rule from `PpuFrameSource` as before.

## Tests
- `python scripts/task.py test Game.Presentation.Tests "FillCanvas|ModernView"`: 25 passed (1.2 min).
- `python scripts/task.py test Game.Content.Tests "Text"`: 9 passed.
- `./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay -Screen fill`:
  - `KUNIO SMOKE OK`, `KUNIO SMOKE VIDEO ok` (14 new `FillScale` cases);
  - canvases 480x270, 854x240, 427x342 for windows 1920×1080 → 5120×1440 → 1280×1024, one per second;
  - final frame `size=427x342 nonblack=112934 colours=13`;
  - audio underruns 0.
- Screenshots (`KUNIO_MATCH_SHOTS`) checked by eye:
  - 854 × 240: field 640 × 190 with 107 black columns each side, HUD band under it;
  - 427 × 342: column 427 × 306 with 18 black lines above and below.
- Headless runs ignore `--resolution`: the viewport stays small, so without `--smoke-window` the canvas is 416 × 234
  (the fractional case).

## Hypotheses / open
- Not checked in a real window by the developer yet: resize by dragging, fullscreen toggle, 4K.
- The cost of large canvases (k = 1 windows up to 831 px wide: 800 × 600 = 480 000 px per frame through `ToRgb`):
  E19.i.

## Handoff
- E19.h: paint art outside `PpuFrameSource.TakenContent` in `MatchRunner.PaintFrame` (now black).
- E19.i: frame time of Fill with `-Perf -Screen fill`; the windows come from `--smoke-window`.
