# E13.a notes

## Files
`src/Game.Core/Flow/MatchConfig.cs` (`MatchConfig`, `TeamLineup`, enums), `tests/Game.Core.Tests/Flow/MatchConfigTests.cs`.

## What it is
Immutable settings with the developer's defaults; a constructor that rejects invalid values; a fixed 47-byte form (version 1), documented in
the type's remarks. One encoding per config. No engine addresses (E13.b maps them). The overtime and half lengths are game seconds.

## Confirmed
- The original's environment menu has rain and wind 0-4, lightning and tornado 0-3 (`ClassicMatchEnvironment`); T358's bytes
  (E12.b) and the developer agree.
- Humans: odd numbers team 0, even numbers team 1 (developer).

## Assumptions to check
- Custom half length limits (30-600 s): the menu's limits are not known (developer / E14.d).
- 14 teams (12 national teams, Japan 1 and Japan 2) and their numbering: E13.c, E13.g.
- Default positions of the humans (first positions) and "position" versus engine object: E12.e.
- The surface numbering is this type's own; T358 value 0 is not identified.
- The default of SELECT (off) and of the view rule (wide, the client's default) are not from the screenshots.
- Wind direction (in the original environment menu) and the seed are not in the config: E13.b.
- Two sides with the same team id are accepted: the developer gave no rule.

## Tests
35 tests: defaults, round trip, stable bytes, human numbers, 30 invalid values, every single-byte change of two configs.

## Handoff
E13.b maps the config to a match start; a change of the layout bumps `Version`.
