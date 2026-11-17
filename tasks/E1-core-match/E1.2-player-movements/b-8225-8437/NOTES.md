# E1.2.b notes

Files: `src/Game.Core/Movements/Player/Movement8225.cs`, cases `Cases8225.cs`, `Cases8437.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 8225 ($06): fresh → 9927, 9CC9, 9FDA, sound $46. Every step A5A7; then `$0466 & $7F == 1` → $0074,X := $24;
  else `$0525 == 0` → 8B6C; else $24 only when `$0300` bit 0 is set. Then 9D29. No friction or integration.
- 8437 ($1D): 9927 when fresh; every step 9CE4, 9D19, 99EB profile 5, 8409.

Hypotheses: $06 = a player shocked by the electric ball (animation $24 flickers while the timer
$0525 runs; $0466 = slot 13 movement); $1D = a dash along the input angle.

Tests: generic player handler test 92/92; match replay green.
