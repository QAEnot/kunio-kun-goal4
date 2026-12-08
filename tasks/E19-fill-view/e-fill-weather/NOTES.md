# E19.e notes: weather over the whole Fill area

## Files
- `src/Game.Presentation/Modern/WideWeather.cs`: `AddParts(ram, rule, viewLeft, viewTop, parts)` (the old
  `bool wide` overload forwards to it). Under Fill the two particle sets alternate like a checkerboard over 256 px
  columns and rows of the particles' vertical period, for every column and row the 640 x 256 area touches.
  Tornado under Fill: visible inside the area, particles placed by object 13's 16-bit screen Y as well.
- `src/Game.Presentation/ClassicPresentation.cs` (added to the scope: it is the only caller): passes the rule and the
  view top; the second set also runs under Fill.
- `tests/Game.Presentation.Tests/Modern/WideWeatherTests.cs`: `FillPrecipitationCoversTheAreaWithTheOriginalDensity`
  (rain 1-4), `TornadoAboveTheCameraIsDrawnUnderFill`.

## Confirmed (ROM)
- Vertical period: effect 4 wraps particle Y at $B2 (07:DB0D); effect 2 falls 4 lines a frame (D908) for at most 45
  frames (D92E: lifetime & $3C < $2F), so Y 0..176, period 180.
- The original's vertical density is not uniform (effect 2 drops die before reaching the bottom), so the lines above
  the camera are compared with the rows of the original window they repeat, not with the window's average.
- Test pitfall: the NMI writes weather OAM slots up to the previous `$05E3`; the sprite builder overwrites later slots
  before the frame callback. In a full versus match ($42) this shows; only weather tiles (7, $73, $74, $76) are compared.

## Tests (2000 steps each, mode $42, 2 random pads, Fill)
| rain | frames | OAM drops matched | per 1000 px centre / sides | above vs repeated rows | below vs repeated rows |
|---|---|---|---|---|---|
| 1 | 4168 | 4808 | 0.217 / 0.218 | 0.106 / 0.103 | 0.245 / 0.243 |
| 2 | 3660 | 4682 | 0.394 / 0.400 | 0.257 / 0.262 | 0.432 / 0.430 |
| 3 | 4884 | 22394 | 0.562 / 0.562 | 0.303 / 0.300 | 0.621 / 0.623 |
| 4 | 4881 | 15928 | 0.520 / 0.520 | 0.335 / 0.330 | 0.548 / 0.550 |
- `WideWeatherTests` 10 passed (the E11.h Wide cases unchanged).

## Hypotheses / open
- The checkerboard of the two sets is a choice (as E11.h's second set), not ROM data.
- Lightning (1) and effects 5/6 stay screen effects of the original window.
