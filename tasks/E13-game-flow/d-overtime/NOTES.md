# E13.d notes

Files: `src/Game.Core/Flow/MatchRules.cs` (new), hooks in `ClassicMatch` (`Rules`, `HalfBreak`, `Over`), `ClassicStepState`, `ClassicMatchFlow`,
`ClassicMatchStep`, `ClassicFieldEvents`, `ClassicPlayerAnimation`, `ClassicSpriteBanks`, `Port/ClassicHudSplit`; `MatchConfig` (overtime and penalties on by
default: developer); `tests/Game.Core.Tests/Flow/OvertimeTests.cs`.

Rules: half length from the settings for both halves; level after half 2 with overtime -> halves 3, 4 of their own length, both played out; level after
the last half -> penalties (still the original's 10-kick series, E13.e) or a draw. Without `Rules` nothing changes (all ROM and replay tests run so).

Confirmed:
- the break without the menu equals the menu's exit with "continue": 6 starts x 1500 steps of random pads (taken over: RNG and what the exit draws, frame
  counter and field state that depends on its parity, $D9, the kickoff bits);
- the kickoff alternates 01 10 01 10 and the clock values are those of T358's run o_tie (there 0:40; here the setting);
- pictures looked at: ends of halves 1-3 plain, "PK!" / "GAME SET" only at the last half, kickoffs of the four halves, penalties.

Differences / decisions: T358's tactics menu between the halves becomes `HalfBreak` (the host may hold the match; E14.h). In the original a level first
half gives the second kickoff to team 1 again (bit of 07:C89C); with `Rules` it alternates (T358, run for a level score and for a lead of either team).
A match with `Rules` does nothing after `Over`; a host that steps `ClassicPresentation` itself must check `MatchRules.IsOver`. The scoreboard says HALFTIME before
the overtime too (T358 shows the same screen).

Not done: end of a T358 match without overtime and penalties was not run (our draw screen is the scoreboard with the team names).
