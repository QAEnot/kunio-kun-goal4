# E1.3.c notes

Files: `src/Game.Core/Movements/Ball/Ball8E21.cs` (with private 972F), cases `Cases8E21.cs`, `Cases8E50.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 972F: 977B; on surface 0 ($0130,X = 0) $0373/$0386/$0399 := 0; Y = owner $04D6; ball X = owner X
  ($0314/$0327), ball Y = owner Y + 1 (word $034D/$0360), planar velocity copied. Leaves Y = owner.
- 8E21 ($11): 9927 when fresh; 972F; if $0399 < $80: $0399, $0386, $0373, $042E, $0420 := 0;
  $0485 := 1 when the owner's $0486 bit 7 is set; 9642.
- 8E50 ($12): 9927 when fresh; 972F; $0074 := 4; if $050D != 0: $0087++, $0074 := 5 while $0087 < 4,
  $050D := 0. If the owner's movement byte is started (bit 7) and its number is not 2: $0465 := $11
  and $0074 := 0.

Hypotheses: $11/$12 = the ball held by a player (dribbling/holding), $12 with a short animation
counter ($050D = a touch event); leaving $12 when the owner changes movement.

Tests: `ContactAndRollingHandlersMatchRom` 27/27; match replay green.
