# E22.k: notes

## Done
- `MatchConfig.MinHalfSeconds` 120 -> 60 (`MatchRules` checks the same constant). The default stays 120 s.
- Match settings: fixed choices 1 / 2 / 3 / 4 min, then the own value; the own value's editor goes from 1 to 10 min. 2 min stays
  selected by default (index 1).
- Lobby room settings (`RoomSettingsScreen`) follow `MinMinutes`: 1-10 min.

## Confirmed
- The clock is $05C1 minutes, $05C0 tens, $05BF units of seconds (`MatchStarter.SetClock`, 1-600 s accepted); 1:00 is written
  as any other length, and the half ends after 60 clock ticks (test below).

## Tests
- `Game.Core.Tests` HeldBreak|MatchConfigTests: 44/44, new `AOneMinuteHalfEndsAfterSixtySeconds` (clock 1:00 at start,
  60 one-second ticks to the break, sooner than the 2-minute half); the bound test now refuses 59 s.
- Tests that use `MinHalfSeconds` (now 60 s): HumanCommands 6/6, TwelveSoak 4/4, Presentation MatchOverTests 1/1.
- Client smoke: MATCH SETTINGS checks Left from the default gives 1 min (`one`).
