# E25.j notes

## Files
- `src/Game.Core/Flow/CornerGuard.cs` (new): corner detection, the pocket, `Apply` (an opponent inside moves to the nearer edge).
- `src/Game.Core/ClassicFieldEvents.cs`: `Apply` right after the set piece setup (rules); `ClassicMatchStep.cs`: after the set
  piece's objects step (rules). Scope widened to ClassicFieldEvents (the entry step).
- `tests/Game.Core.Tests/Flow/CornerGuardTests.cs`: the pocket's lines; 8 random 6 v 6 matches: no opponent in the pocket
  on any corner step (3 corners, 638 steps), every set piece ends.

## Confirmed
- 01:BF7E: taker table, index ($5C bit 3, right, bottom, team): goal-line set pieces give keepers $0A/$0B to the defenders
  (goal kicks) and 02/04 to the attackers (corners). 01:BF8E corner spots (9B,30) (76,158) (365,30) (38A,158).
- At set piece entry: `$5C` = $44 throw-ins, $48 goal-line set pieces (taker $0A/$0B goal kick, else corner).
- Penalty area (03:B0AE): Y $60..$120, front line $F8 − (Y−$60)/8 left, $308 + (Y−$60)/8 right. Developer chose the
  penalty area as the pocket's limits (2026-12-15).

## Tests
- CornerGuardTests 2/2; HumanSetPieceTests|PauseFlowTests|FieldEvents 14/14.
