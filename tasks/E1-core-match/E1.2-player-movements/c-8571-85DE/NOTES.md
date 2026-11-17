# E1.2.c notes

Files: `src/Game.Core/Movements/Player/Movement8571.cs` (with private 8608), cases `Cases8571.cs`, `Cases85DE.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 8571 ($24): fresh → A03F with Y = 0 (skill bit 0: $24 becomes $2F, PLA PLA abort), 9927 with A = $1C,
  9D19, 8608, A1F7 variant 1 with Y = 8608's table index (A1F7 stores it in $44), 99EB profile 4,
  Y velocity negated (two's complement word). Running: only at $0087 = 1 — $0094 = 2: 9CC9 + sound $3B;
  $0094 = 3: 99EB profile 4, then two rounds of (ASL/ROL Y velocity, ASL/ROL X velocity). Tail 8521.
- 85DE ($2F): fresh → 9927, sound $3C, 9D19, 8608, A1F7 variant 1, 99EB profile 3, Y velocity
  arithmetic shift right. Tail 8521.
- 8608: $0496 := 06:861B[((($0496 >> 1) | $04A3) >> 4)], Y = index.
Generator bound `i / 2 % 2` (A1F7 variant 1, see E1.2.d).

Hypotheses: $24 = a slide tackle that pauses at frame 2 and bursts at frame 3; $2F = its skill
version (entered from $24 via skill bit 0).

Tests: generic player handler test 81/81; match replay green.
