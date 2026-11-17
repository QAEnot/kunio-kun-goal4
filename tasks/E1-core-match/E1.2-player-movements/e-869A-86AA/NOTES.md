# E1.2.e notes

Files: `src/Game.Core/Movements/Player/Movement869A.cs`, cases `Cases869A.cs`, `Cases86AA.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 869A ($2B): fresh → 9927; every step 9A7A friction 1, 8409.
- 86AA ($25): fresh → 9927, A1F7 variant 1, $0496 = $04A3 | 06:86E9, $04A3 ^= $80. Every step:
  Y = ($046C << 1) + (facing bit 7 clear ? 1 : 0); $0496 += 06:86E5[Y]; 99EB profile 7; 8409.
  Subtype bound `i / 2 % 2` as in E1.2.d (same A1F7 variant).

Hypotheses: $25 = a curved run (angle turns each step by a table value chosen by subtype/facing).

Tests: generic player handler test 79/79; match replay green.
