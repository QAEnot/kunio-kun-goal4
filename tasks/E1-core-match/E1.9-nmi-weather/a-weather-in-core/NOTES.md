# E1.9.a notes

## Files
- `src/Game.Core/Weather/ClassicWeather{A,B,C,D}.cs` — moved unchanged from `src/Game.Presentation/Port/` (namespace
  `Kunio.Game.Core`); their ROM differential tests stay in `tests/Game.Presentation.Tests/Port/Weather*Tests.cs`.
- `src/Game.Core/Sound/ClassicNmi.cs` — `Weather(ram, rom)`: when `$4F` & $C0 = $C0 (07:FBBB..FBC8 choose FC3D)
  it runs D993, D891, DB78, DA81, DCB1 (FCAF..FCBB). Called for every NMI kind Core models, after the sink and
  before the sound driver (FCBE): `Frame`, `FlushWait`, `FlushFrame` (only inside a scope with frames, like the sound
  driver) and `StepFrames`.
- `src/Game.Presentation/Port/ClassicNmiFrame.cs` — overload `coreEffects: false` skips weather and the sound driver
  (keeps the C308 bank switches); the old overload is unchanged (its ROM test still covers the full handler).
- `src/Game.Presentation/ClassicPresentation.cs` — uses `coreEffects: false`; the save/restore of `$0700-$07FF` and
  `KnownCoreGap` are removed.
- `tests/Game.Presentation.Tests/ClassicPresentationTests.cs` — no exception for `$0466` any more.

## Confirmed
- `ClassicPresentationTests` (3 seeds × 3000 steps): headless Core and the presented run agree on every simulation
  byte including `$0466` (before: 82→02 and 84→04 differed). So headless Core now clears the selector's bit 7 as the
  console does.
- Order is the ROM's: the presented frame is rendered in the sink with OAM already transferred (EE5A runs first in the
  handler), then Core applies the weather (which writes the OAM buffer for the next frame), then the sound driver.
- Content pack: every ROM table the weather reads is inside `data/rom-ranges.json`, including the code-as-data window
  07:D891 + `$05E4` (D925, all 256 offsets present). PackBuilderTests (3 × 6000 steps, full ROM vs pack) pass.

## Tests
Full solution: Core 417 passed / 5 skipped, Presentation 108 / 1 skipped (palette check needs the private
export), Oracle 82 / 1, Content 35. No Core test or hash changed: the existing tests do not pin states from runs
where the weather initialises in Core (trace replays adopt recorded NMI effects).

## Hypotheses / handoff
- FC3D also sets `$55` := 0 and increments `$51`; Core does not model them (presentation-owned, measured in E4.3.n).
- Netplay (E5): the weather is now part of the deterministic step, as required.
