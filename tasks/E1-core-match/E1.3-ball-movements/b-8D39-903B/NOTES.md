# E1.3.b notes

Files: `src/Game.Core/Movements/Ball/Ball8D39.cs`, `tests/.../Movements/Ball/Cases8D39.cs`, `Cases903B.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 8D39 ($0F): `$0459,X := 2`, `$0525 := 0`, falls into 8D43 (movement 2: 9927/9856 when fresh — always
  fresh here since 2 < $80 —, far $0C, 9642). Reused `ClassicBallCarry.RunHandler`.
- 903B ($18): 9927 when fresh; every step `$04B0 := 0`, 9CC9, 93D1 A=8, 9B95, 9642, B1D3, `$0465 := 7`.
  Note the absolute `$0465` (the ball slot), not `$0459,X`.

Hypotheses: $0F resets the electric-ball timer and restarts the carry state; $18 rolls the ball
along angle 0 at speed factor 8 and hands over to rolling movement 7.

Tests: `ContactAndRollingHandlersMatchRom` 19/19; match replay green; headless run now stops at
step 1610 on ball $10 (E1.3.f).
