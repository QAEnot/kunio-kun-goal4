# E17.c notes

## Files
- `src/Game.Core/Flow/T358Passes.cs` (was `HeldPasses.cs`): the hack's pass state and routines.
- Hooks: `ClassicMatchStep.Objects` (Tick), `ClassicPassSetup` (human check 0D:BEF0, `$072C`, target, profile 16:9D92),
  `ClassicBallPass` (16:8937 after the setup, flat only without the shot), `ClassicShot` (curl 16:8400, flight 3D:7000),
  `ClassicBallMotion.ResetPower` / `ClassicActionTransition` (9856 clears `$078F`), `ClassicPadRouter` (E17.a's hook removed),
  `ClassicMatch` (snapshot: `T358Passes.Size` = 11, same length as E17.a's).
- `tests/Game.Core.Tests/Flow/T358PassesTests.cs` (was `HeldPassesTests.cs`): 7 tests.
- `research/T358Sprites/Passes.cs`: `passes calls <aim hex> <hold>` (PC hits of 9D92, 8937, 8B18, 8993 and the ball's flight).
- `research/notes/T358-PASSES.md`: corrected (8937 once a pass; ground passes turn too; lead; angles; curl 8400; `$078F`).

## Confirmed (runs and reading)
- 16:8937 runs once a pass, in the frame the ball leaves, after the setup; a held ground pass turns into the shot too.
- 16:8B05 adds a near teammate's speed (clamped) to the ball's.
- The shot's curl is 16:8400, not 06:96DA; `$078F` keeps the shot from falling into movement 6 for 16 frames.

## Deviation from the hack
- `T358Passes.ShotPresses` = 1, not 3: the remake's (the original's) ball leaves about 8 frames after the press, the hack's 14-22, so the
  hack's 3 ("A still down at the kick") is 1 here.
- The hack's control (one player a pad, Select to the keeper, passes to the captain to the controlled player) is not taken.

## Hypotheses
- The press counter's phase (`$0300` & 3 = 0 here) and the frames of `$072B`/`$072C`/`$7BBE` relative to the objects.
- `$0784` (set by the profile): use not traced.

## Tests
- `T358PassesTests` 7/7; `Game.Core.Tests.Flow` 95/95; Penalties/Snapshot/PassSetup/Shot/MatchRules filter 41/41.

## Handoff
- The developer may come back to the controls later ("возможно вернёмся к этому позже").
