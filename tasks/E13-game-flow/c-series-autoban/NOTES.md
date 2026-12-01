# E13.c notes

Files: `src/Game.Core/Flow/Series.cs`, `tests/Game.Core.Tests/Flow/SeriesTests.cs`, `MatchConfig` (autoban limit only).

Rules implemented (developer, 2026-12-01): no win limit; used teams are marked, not blocked; autoban yes/no with a number, random, the same
teams for both sides; the pool is 14 teams (12 + Japan 1 and 2; confirmed by E12.e against the ROM rosters). Deterministic by a 32-bit seed,
18-byte form for lobby and hash.

Developer's answers (2026-12-01, second round; applied): the score counts won games, draws count for nobody; the national teams the sides played
with are marked red (one mark for both sides' lists: our reading of "exactly these teams are marked"); autoban is drawn once, at the start of the
series, and not available later; at most 10 teams for now (`MatchConfig.MaxAutoban`; a future higher limit must leave at least one team, the
same for both sides).

Not done: the series is not wired to anything (E14.c, E6). Binary form 16 bytes.
Tests: `SeriesTests`; full run in the report.
