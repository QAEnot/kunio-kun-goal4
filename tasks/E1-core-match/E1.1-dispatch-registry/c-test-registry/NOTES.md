# E1.1.c notes

Files: `tests/Game.Core.Tests/Movements/MovementCases.cs` (`PlayerMovementCases`,
`BallMovementCases`), 51 files `Movements/Player/Cases<ADDR>.cs` (65 cases, including the
non-handler `A5A7` cases for movements 01/09/0A), 15 files `Movements/Ball/Cases<ADDR>.cs`
(helpers AD41/B1D3/B217/9FE0 included; no movement = `3 + i % 0x15` as before).
Per-movement subtype bounds moved into `Case(..., subtype)` hints with their original comments.
`ClassicActionMotionTests.RunCore` dispatches registered handlers through the Core tables
(`RunRegisteredHandler`); a registered address whose gate rejects the movement throws
`NotSupportedException` like the old direct `RunHandler` call.

Tests: Core 334 cases before and after (same count), same single known failure.
