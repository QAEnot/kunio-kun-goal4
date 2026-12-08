# E19.d notes: field view and sprites of the Fill area

## Files
- `src/Game.Presentation/ClassicPresentation.cs`:
  - `FieldViewWidth` and `FieldViewHeight`: 640 × 256 under Fill, otherwise as before;
  - `RenderField` under Fill:
    - left `FillView.Left($EC)`, top `FillView.Top($EE)`;
    - the field layer renders 640 × 256;
    - footprint columns enter the view as under Wide;
    - sprites drawn with `offsetY = camY − top`;
    - no masked left column;
  - before `Build`, sets `Sprites.FullHeight` from the rule.
- `src/Game.Presentation/Modern/SpriteLayer.cs`:
  - `FullHeight`. Parts get a 16-bit Y relative to the camera copy's top, from the object's Y, `$F5` and Z, the
    values whose low bytes far $14 stores in `$03D5`/`$03C2`. Metasprite Y offsets count as signed. Without the
    8089 Z limit or the HUD line `$56`.
  - New `Render` overload with `offsetY`: rows start at 0 when it is non-zero. The line buffer is on the stack up
    to 1024 px.
- `src/Game.Presentation/Modern/T358Players.cs`: `Emit(..., full)`, the same 16-bit Y for T358 pieces. This file was
  added to the scope.
- `tests/Game.Presentation.Tests/Modern/FillViewTests.cs` (new): Fill on grounds 0 and 2, plus a Wide control. With
  `KUNIO_SCREENSHOTS` set it saves PNGs.

## Confirmed findings
- **Under Fill every visible player inside the area is drawn**, including above the camera's top and below the
  original's HUD line. The test counts play steps only.
- **The metric must exclude `$59 ≠ 2`.**
  - In the setups (`$59 = 1`) the sprite list holds only a few objects, while `$D9` keeps flags of the step before.
  - The frames of a step are drawn before its far $14.
  - With those included, Wide misses 4 % as well, so it is not a Fill effect.
- **`ClassicMatchOptions` mode `$20` is a penalty-family start:** only the kicker and the keeper are animated (the
  others have animation `$7F`). The test uses `MatchStarter.Mode` ($42, versus).
- **Classic and Wide are unchanged:** with `FullHeight` off, Emit and Render are the old code.

## Tests
- `FillViewTests`, 2500 steps, random pads 0 and 1, versus match, wet field:

  | case | field frames | visible in the area | drawn | above the camera's top | below line 192 |
  |---|---|---|---|---|---|
  | Fill, ground 0 | 7357 | 28 608 | 28 608 (100 %) | 63 | 3690 |
  | Fill, ground 2 | 7302 | 24 807 | 24 804 (99.99 %) | 210 | 1956 |
  | Wide, ground 0 (control) | 7372 | 13 656 | 13 656 (100 %) | 0 | 0 |

  In every Fill field frame the view is 640 × 256 at `FillView.Left/Top` of the frame's camera.
- `dotnet test tests/Game.Presentation.Tests --filter "Modern|Kit|T358|Sprite|MatchOver"`: 38 passed. This includes
  the Wide and Classic compose equality and the classic OAM comparison.

## Hypotheses / open
- 3 player-frames out of 24 807 were not found on ground 2. They are probably covered by background-priority tiles
  or the 24 × 34 px box missed them; not investigated.
- Weather under Fill still uses the 256 px OAM set (E19.e).
- `ModernView.Compose` does not handle Fill yet (E19.f), so a Fill match shows console frames there.

## Handoff
- E19.e: `Weather.AddParts` for the Fill area (`offsetY` is already applied by `Render`).
- E19.f: crop the drawn area from `ViewPixels` (640 × 256, `FieldViewX/Y`).
