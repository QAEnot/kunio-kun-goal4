# E1.3.a notes

Files: `src/Game.Core/Movements/Ball/Ball8CE1.cs`, cases `Cases8CE1.cs` (`contacts: false`), `Cases8CE2.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 8CE1 ($00) = RTS.
- 8CE2 ($16): fresh → 9927, $04C9 := $40, 949C profile 5. While $042E,ball < $80: $04B0 += $04C9 & $FC,
  93D1 A = 2, X/Y velocity += slot-13 velocity words ($03F5/$0403, $0411/$041F). Then 9642, 9B95, 8F97.
  Same spin pattern as player 884E ($55), with $04C9 = $04BD + 12.

Hypothesis: $16 = the ball of a spinning (curving) shot/pass, carried by the slot-13 velocity.

Tests: `ContactAndRollingHandlersMatchRom` 27/27; match replay green.
