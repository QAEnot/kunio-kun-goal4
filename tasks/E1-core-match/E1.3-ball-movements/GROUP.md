---
id: E1.3
title: Remaining ball movement handlers (06:8CAF table)
depends: E1.1
---

# E1.3 Remaining ball movement handlers

Same rules as E1.2 with the ball table 06:8CAF (object X = 12): new files
`src/Game.Core/Movements/Ball/BallMovement<ADDR>.cs` (register in `ClassicBallMovementTable`) and
`tests/Game.Core.Tests/Movements/Ball/BallCases<ADDR>.cs`; the generic test is
`ClassicBallRollTests.ContactAndRollingHandlersMatchRom` (12,000 cases).
