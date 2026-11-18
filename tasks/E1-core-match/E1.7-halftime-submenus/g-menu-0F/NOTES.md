# E1.7.g notes

Files: `src/Game.Core/Screens/HalfTime/ClassicMenuScreen0F.cs`, `tests/.../Screens/ClassicMenuScreen0FTests.cs`; routing $59 = $0F.

Confirmed (ROM differential, 3000 states: 2818 compared, 796 entries; 181 D062 exits, 1 PPU fade read):
- B4D6: object 12 sprite setup; unless $5B = 4 the bracket advances from round $054A (05:B501, 4 entries;
  5..6 point into other code): round 0 seeds $054B..$0550 from 05:B5D4 (+6 / +12 when $0555 ≥ $5A / $78);
  B588 = bye (an empty side: the other team becomes $052D | $80, $052C := 0, stop); B5A6 = match winner
  (empty side loses; otherwise $0300 bit 0 picks the loser, marked | $80); winners $0551..$0554.
- B5E6 draws six names (05:B744 + team · 8 through AD91), marks the player's two teams (B6EF, tile $AA
  for consecutive entries), and the bracket lines (B6B5, 05:B7C6 records, $0691 = 4 → +32 writes),
  repeated $054A times.
- State 1: pad 1 A/B/Select/Start → sound $33, D047/D062, $59 := $5B, $0529 := 4, $055A := 6.

Hypothesis: the tournament bracket shown between matches; from half time ($5B = 4) display only.
