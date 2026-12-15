# E25.i notes

## Files
- `src/Game.Core/Flow/Penalties.cs`: `KickingKeeper`: in a shootout (`$57` bit 5) the kicking keeper (`$05CC` & $0F = $0A/$0B)
  gets `$067C+X` = $80.
- `src/Game.Core/ClassicAiTeam.cs`: called after 03:B0AE (`KeeperZones`) in a match with rules.
- `tests/Game.Core.Tests/Flow/PenaltiesTests.cs`: `AGoalkeeperWhoKicksDoesNotCatchTheBall` (CPU shootout: kicks by $0A and
  $0B, the kicker is a keeper outside his zone, the defender a keeper, no kick ends by the kicker's catch).

## Confirmed
- 03:B0AE forces `$067C` = 0 for both keepers in a shootout; `$067C+X` bit 7 selects the field contexts in 04:B505 and
  the field contact in 06:AD41 (`$1C` = 0); a keeper's contact in a shootout sets `$5C` = $40 (the kick ends as a save).
- In the test's run the keepers' kicks ended by the defender's catch (`$5C` = $40) and by a goal (`$5C` = $42): they shot.

## Tests
- PenaltiesTests|HumanPenaltyTests|HumanSetPieceTests 20/20.
