# E25.e notes

## Files
- `src/Game.Core/Flow/PauseFlow.cs`: `Step(ram, state, flag)`; flag false leaves `$5C` alone.
- `src/Game.Core/ClassicMatchStep.cs`: sub-screen 6 (set piece) runs PauseFlow in a match with rules and, while paused,
  only DE47 and the camera (as the paused play step); `PauseSounds` shared with sub-screen 2.
- `tests/Game.Core.Tests/Flow/PauseFlowTests.cs`: `ASetPiecePausesAndResumes` (CPU vs CPU until the first set piece).

## Confirmed
- The ROM pauses only in sub-screen 2 (07:C615); the set piece (sub-screen 6) ends when `$5C` is 0, so its pause
  cannot use `$5C` bit 7. Not in the ROM: developer's request 2026-12-15; the classic mode (no rules) is unchanged.

## Tests
- PauseFlowTests 9/9; SetPiece|MatchStep|HumanCommands 14/14.
