# E1.7.f notes

Files: `src/Game.Core/Screens/HalfTime/ClassicMenuScreen0B.cs`, `tests/.../Screens/ClassicMenuScreen0BTests.cs`; routing $59 = $0B.

Confirmed (ROM differential, 3000 states: 2818 compared, 731 entries; 180 D062 exits, 2 PPU fade reads):
- A58D entry: figure 0 movement 7, object 2 cursor, sprite banks $34..$37, sound 0.
- State 1: cursor over 05:A673 entries (8205 table), sound 05:A6C9[$05CA & 7] (or 05:A6D1[$0529 & 3]
  for $80+ entries) on every move; A/Start: sound $33, fade out (D047/D062), $59 := 4.
- Hidden sound test: Select on entry 5 while pad 1 holds left ($04 bit 1) → $05CA = 8, $05CB = 0;
  right/left ∓/± $10 (floor 0), down/up ∓/± 1, clamp to $50; A requests $05CB, B requests 0,
  Select/Start close ($05CA = $FF); number shown as two hex digits at $20E5.

Hypothesis: the music screen with a hidden sound test.
