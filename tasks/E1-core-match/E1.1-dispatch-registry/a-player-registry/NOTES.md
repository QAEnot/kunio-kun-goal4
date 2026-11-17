# E1.1.a notes

Files: `src/Game.Core/Movements/ClassicMovementTable.cs` (delegate `ClassicMovementHandler`,
`ClassicPlayerMovementTable`, shared `ClassicMovementEntry`), registration blocks at the end of
`ClassicGroundMovement.cs`, `ClassicAirMovement.cs` (gate `ClassicAirMovement.Handles`),
`ClassicPlayerHandlers.cs`, `ClassicPlayerBallAction.cs`; `ClassicMatchStep.Player` uses
`TryGet(handler, movement & $7F)`. Helpers listed in the card are now `internal`
(`Skill` was already public).

Design notes: the dictionary field has no initializer (partial-class field initializers run in an
unspecified file order; the first `Add` creates it); the explicit static constructor makes the
type not `beforefieldinit`, so every registration runs before the first `TryGet`. The gate is a
predicate passed to `Add`, not an exception: falling back after a throw would need a RAM rollback
because 802D's pointer writes already happened.

Tests: full Core suite 333/334 before and after; the only failure is the known
`HeadlessRunReachesTheResultsScreen` (step 1037, ball movement $0B unported), identical message
before and after the refactor.
