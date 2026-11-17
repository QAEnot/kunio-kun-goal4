# E1.3.e notes

Files: `src/Game.Core/Movements/Ball/Ball926B.cs` (both handlers, shared tail 92C8),
`tests/Game.Core.Tests/Movements/Ball/Cases926B.cs`, `Cases929F.cs`;
`ClassicBallCarry.AngleVelocity` (93D1) made `internal`.

Confirmed (listing + ROM differential):
- 926B ($17), on entry: 9927, 9856; facing `$04A3 ^= $80`; angle `$04B0 = ((($0300 & 7) << 4) | $04A3) & $F0`
  (frame counter randomizes the angle within the half-plane); 93D1 A=2, 949C A=4, one 9B95.
- 929F ($0B), on entry: 9927, 9856; facing copied from the owner `$04D6`, angle = facing | $40;
  9CC9, 93D1 A=2, 949C A=2, 98D3.
- Tail 92C8: 9642, 9B95, `$0459 = 6` (a fresh movement 6 next step).

Hypotheses: $17 = a deflection that bounces the ball back (facing flipped); $0B = the ball leaving
the owner forward (seen in the headless run after a contact).

Tests: `ContactAndRollingHandlersMatchRom` 17/17 (12,000-state cases each for both new entries);
match replay green; headless run passed step 1037 (was stopped on $0B).
