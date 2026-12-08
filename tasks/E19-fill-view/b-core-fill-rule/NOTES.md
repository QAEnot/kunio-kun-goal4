# E19.b notes: the Fill view rule in Core

## Files
- `src/Game.Core/Modern/WideView.cs`:
  - `ClassicViewRule.Fill = 2`;
  - `FillView`: `Width` 640, `Height` 256, `Left`, `Top`, `Up`, `Contains`.
- `src/Game.Core/ClassicSpriteVisibility.cs`: far $14 under Fill.
  - Horizontal test: X is inside `FillView`.
  - Vertical: the page `(Y − Z) − camY` in `−Up..255`. The same applies to the shadow ($20) entries, through `OnPage`.
  - The RAM bytes it writes are the original's.
- `src/Game.Core/ClassicMarkers.cs`: 07:CC4A under Fill.
  - Horizontal: inside `FillView`.
  - Vertical: `Y − camY` in `$18 − Up .. $DF`.
- `src/Game.Core/ClassicMatch.cs`:
  - the `ViewRule` setter accepts Fill;
  - snapshot flag bit 3 is Fill; flags with bits 1 and 3 together, or bits above 3, are rejected;
  - the hash covers the flags, as for Wide.
- `tests/Game.Core.Tests/Modern/FillVisibilityTests.cs` (new, 26 cases).
- `tests/Game.Core.Tests/Modern/WideVisibilityTests.cs`. Two expectations changed because flag 8 and rule 2 are now
  valid: the test now uses flag 16 and rule 3. The scope was widened for this.

## Confirmed findings
- **`Up` is 0..63, not 0..36 as the design said.**
  - For camera Y 149..175 the area is clamped to the field's bottom (top 112), so `Up = camY − 112`, up to 63.
  - Corrected in E19.a NOTES.
  - The area's bottom (`Top + 256`) stays inside the original page for every camera Y from 0 to $AF (test).
- **Fill ⊇ Wide.**
  - The Fill area contains the Wide view at every camera X from $40 to $2C0 (test).
  - In random-pad matches, as long as the Wide and Fill runs keep the same positions, no player is visible under
    Wide but not under Fill.

## Tests
- `dotnet test tests/Game.Core.Tests --filter "VisibilityTests|ClassicMatchTests|Marker"`: 43 passed. This includes
  `VisibilityMatchesRomInBank04` and `MarkersMatchRomInBank06` (Classic against the ROM, unchanged).
- Wider filter `Marker|Oracle|Snapshot|Soak`: 22 passed.
- `Game.Presentation.Tests` builds with 0 errors.
- `FillMatchesFlagTheAreaAndAreDeterministic`: random pads, 4000 steps, wet field 0x50. Fill was run beside Wide:

  | ground | play steps | player-steps visible > 16 px past 16:9 | visible > 16 px above camera | footprints past 16:9 | steps with equal positions | Wide-visible, not Fill |
  |---|---|---|---|---|---|---|
  | 0 | 3811 | 3992 | 225 | 188 | 673 | 0 |
  | 1 | 3788 | 3790 | 374 | 224 | 959 | 0 |
  | 2 | 3807 | 3852 | 221 | 501 | 268 | 0 |

  A Fill save/load at 2000 steps gives the same hash 2000 steps later.

## Hypotheses / open
- `MatchConfig` cannot carry Fill yet: `Write` encodes anything that is not Wide as Classic. That is E19.c.
- The presentation treats Fill as Classic: `== Wide` tests in `ClassicPresentation`, `SpriteLayer` and
  `ModernView`. That is E19.d and E19.f. Until then the client must not start a Fill match.

## Handoff
E19.c (config byte), E19.d (render `FillView.Left/Top` 640 × 256).
