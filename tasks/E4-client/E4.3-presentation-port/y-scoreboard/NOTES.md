# E4.3.y notes

## Files
- `src/Game.Presentation/Port/ClassicScoreBoard.cs` — `Scores` (01:B55C with B5F3/B858 name, B6D8 digit) and
  `Border` (01:B955/B97D).
- `tests/Game.Presentation.Tests/Port/ScoreBoardTests.cs` — ROM differential tests.
- `src/Game.Core/Sound/ClassicNmi.cs` — sink event `IClassicFrameSink.PpuRoutine(ram, bank, routine)` (default no-op).
- `src/Game.Core/ClassicCrowdSetup.cs` — reports 01:B55C and 01:B955 before their RAM effects (RAM unchanged).
- `src/Game.Presentation/ClassicPresentation.cs` — draws both on a RAM copy; far $10 and far $05 now also apply the
  sprite CHR banks of their final `JSR EE9A` (same mechanism as E4.3.x).

## Confirmed
- `01:B55C: 3000 ROM calls match (PPU writes and RAM)`, paths: name, name on sub-screen 7 (B858), one digit, two digits.
  Inputs: team id low nibble any (16 name pointers at B650), score nibbles 0..9 (10 digit pointers at B754).
- `01:B955: 2100 ROM calls match`, grounds 0..2 (the three entries of B9A8).
- Rendered score screen (seed 12345, a5-field-a, second goal): the scoreboard shows "ARGENTINA" and "2". So the
  opponent team (id 1) of the a5 captures is Argentina (team-sheet prototype of 2026-11-19).
- Full solution: Core 417/5 skipped, Presentation 110/1, Oracle 82/1, Content 35.

## Hypotheses / open
- Only one team is visible in the frame checked (the scoreboard scrolls with the camera); the other half was not
  inspected.
