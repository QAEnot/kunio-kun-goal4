# E16.d notes

## Files
- `src/Game.Presentation/Modern/T358Players.cs`: `InPlay`; `Update` skips other screens (the frames stay); the shape comparison
  checks the original's table entry, direction list and script pointers against $8000 instead of reading through them.
- `tests/Game.Presentation.Tests/Modern/T358PlayersTests.cs`: every index 0-255 with six directions on the play screen and after a goal.

## Confirmed
- Cause: the shape comparison read the original's script pointer of a movement index from another table (the test reproduced it
  before the fix: "Pointer read $2F01 reached unmodelled I/O or PRG RAM").

## Tests
- `T358PlayersTests|Sprite`: 25 passed (the new test failed before the fix).
- Flow smoke Korea vs Senegal (`KUNIO_FLOW_TEAMS=13,12`): the whole game with goals to the results screen.
