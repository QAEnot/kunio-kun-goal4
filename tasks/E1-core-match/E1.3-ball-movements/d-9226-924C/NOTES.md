# E1.3.d notes

Files: `src/Game.Core/Movements/Ball/Ball9226.cs`, cases `Cases9226.cs`, `Cases924C.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 9226 ($0E), no fresh check: 9927 with A = $0A (the ball is immediately a started $0A), planar
  velocity copied from the owner $04D6, 94B2 (gravity $043C/$044A := 06:94D7/94D8), then 925F.
- 924C ($0A): fresh → 9927, 9CC9, 949C profile 1, 98D3; then 925F.
- 925F: 9642, 9B95, B1D3, 8F97.

Hypotheses: $0E = the ball dropped from the owner keeping its velocity; $0A = a short pop-up.

Tests: `ContactAndRollingHandlersMatchRom` 27/27; match replay green.
