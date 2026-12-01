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
- Lengths (developer, 2026-12-01): half 120-600 s, overtime half 30-600 s. The step of the menu is not known.
- 14 teams (12 national teams, Japan 1 and Japan 2) and their numbering: E13.c, E13.g.
- Default positions of the humans (first positions) and "position" versus engine object: E12.e.
- The surface numbering is this type's own; T358 value 0 is not identified.
- SELECT off by default (developer). The view rule default (wide) is the client's.
- Wind blows both ways at random (developer); the seed is not in the config: E13.b.
- The same team for both sides only with `AllowSameTeam` (flag bit 7, default off: the developer asked for a separate setting; the default is an assumption).
- The version stays 1: no file or peer uses the form yet.

## Tests
36 tests: defaults, round trip, stable bytes, human numbers, 31 invalid values, every single-byte change of two configs.

## Handoff
E13.b maps the config to a match start; a change of the layout bumps `Version`.
