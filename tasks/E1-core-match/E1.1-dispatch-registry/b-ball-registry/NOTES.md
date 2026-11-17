# E1.1.b notes

Files: `src/Game.Core/Movements/ClassicBallMovementTable.cs`, registration blocks at the end of
`ClassicBallCarry.cs` (8D6A 8D43 90DA 9147 935A 938D 8D55), `ClassicBallPass.cs` (8E8F),
`ClassicShot.cs` (8EE9), `ClassicBallRoll.cs` (8F7B 8FEE 8FC8 905F); `ClassicMatchStep.BallHandler`
uses the table. No gates (each ball class already throws for movements it does not handle).

Tests: as E1.1.a (same run).
