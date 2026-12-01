# E13.c notes

Files: `src/Game.Core/Flow/Series.cs`, `tests/Game.Core.Tests/Flow/SeriesTests.cs`, `MatchConfig` (autoban limit only).

Rules implemented (developer, 2026-12-01): no win limit; used teams are marked, not blocked; autoban yes/no with a number, random, the same
teams for both sides; the pool is 14 teams (12 + Japan 1 and 2; confirmed by E12.e against the ROM rosters). Deterministic by a 32-bit seed,
18-byte form for lobby and hash.

Assumptions (ask the developer):
- marks are kept per side; the score counts won games, a draw counts for nobody (shown as two digits, 0-99);
- bans are drawn anew for every game, among teams neither side has used ("available"); with fewer left, the number shrinks, at least one
  unused team stays;
- with "same team" off at least two teams stay in the pool, so the limit is 12 instead of 13 (`MatchConfig` too).

Not done: the series is not wired to anything (E14.c, E6). T358 was not traced for this.
Tests: 9 new in `SeriesTests`; full run in the report.
