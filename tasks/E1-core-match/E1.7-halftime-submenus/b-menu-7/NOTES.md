# E1.7.b notes

Files: `src/Game.Core/Screens/HalfTime/ClassicMenuScreen7.cs`, `src/Game.Core/Screens/ClassicVramFlush.cs`
(07:EFAD RAM effects), `tests/Game.Core.Tests/Screens/ClassicMenuScreen7Tests.cs`;
`ClassicHalfTimeMenu`: helpers made internal, `Tables(table)`, `FadeOutToEnd`, routing of $59 = 7,
81DD carry fix.

Confirmed (ROM differential through far $12, 3000 random states: 2989 compared, 729 of them entries
with the E828 screen load, the 9FEB drawing loop and the ECA9 NMI; skipped: 9 exits through D062,
1 PPU fade read, 1 original hang at 81FF):
- states 0..5 (05:9820) as documented in the class summary; 9C05 scrolls $F2/$F3 by 4 towards 256
  in state 5 and back otherwise; 9DC2 places 12 objects from 05:9F08/9F1A by formation $0530 · 6 + slot.
- 9D73 checks the new player against the team's earlier slots (duplicate → sound $34).
- 9D2B relies on carry 0 left by 82B0 (ADC #$20 + $31 cannot overflow).

Hypotheses: the screen edits the formation ($0530), the six field players ($0532 + 2·slot + team)
and 2-bit options in $05D3 (state 5, nine entries).

Effect on the headless harness: 78/78 runs (26 starts × seeds 12345, 1, 42) reach the results screen.
