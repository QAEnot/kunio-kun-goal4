# E1.2.h notes

Files: `src/Game.Core/Movements/Player/Movement8B27.cs`, cases `Cases8B27.cs`, `Cases8B37.cs`, `Cases8B59.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 8B27 ($43): fresh → 9927, 9B60 launch $0A, 8B44; every step 8A1F.
- 8B37 ($47): fresh → 9927, 9B60 launch 0, 8B44; every step 8A1F.
- 8B44: $0496 := $04A3 | $40, 99EB profile 5, sound $38 (fresh path only: the running path branches
  straight to 8B56 = JMP 8A1F).
- 8B59 ($44): fresh → 9927, launch 4; every step A133 and 8750.

Hypotheses: $43 = knocked into the air (8C8B forces it on state bit 0), $47 = a small hop backwards
(812E chooses it when the linked partner is hit), $44 = a high knock-back flight.

Tests: generic player handler test 95/95; match replay green.
