# E1.2.d notes

Files: `src/Game.Core/Movements/Player/Movement862B.cs`, cases `Cases862B.cs`, `Cases8651.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 862B ($27): fresh → 9927, A1F7 variant 1 (Y = dispatch Y), 9D19, $042E/$0420/$044A/$043C := 0,
  99EB profile 3. Every step: 8409.
- 8651 ($2A): fresh → 9927, 9D19, the same four bytes cleared. Every step: $0094,X = 0 → 9A7A
  friction 1, else 99EB profile 4; then 8409.
- A1F7 variant 1 (06:A274) picks the subtype from 06:A287[$04B0 >> 5]: 0, 1 or $FF = keep; 9927
  clears $046C first, so the game only produces subtypes 0/1. Generator bound for $27: `i / 2 % 2`
  (unbounded subtypes reached sound request $FF through the animation script).

Hypotheses: $27/$2A are ground slides (profile velocity along the new angle, no vertical motion).

Tests: generic player handler test 79/79 (with E1.2.e); match replay green.
