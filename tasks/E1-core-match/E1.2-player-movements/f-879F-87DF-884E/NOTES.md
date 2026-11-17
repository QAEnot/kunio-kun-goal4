# E1.2.f notes

Files: `src/Game.Core/Movements/Player/Movement879F.cs`, cases `Cases879F.cs`, `Cases87DF.cs`, `Cases884E.cs`.

Confirmed (listing + ROM differential, 12,000 states each):
- 879F ($56): fresh → 9927, sound $2B, 9B60 launch 0. Every step: 8C72 copies X/Y velocity words from
  object Y = $04CA,X; A1F7 variant 0 with that Y; A133; 8750.
- 87DF ($57): fresh → 9927, sound $2B, $0496 = $04A3 | $40, launch $0A; 8750.
- 884E ($55): fresh → 9927, $04BD = $40, launch 8, 9FDA, sound $39. While $042E,X < $80:
  $0496 += $04BD & $FC, 99EB profile 4, X velocity += word $03F5/$0403, Y velocity += word $0411/$041F
  (slot 13 of the velocity arrays); then 8750.
- New private helper 06:8C72 (copy planar velocity from object Y).

Hypotheses: $56 = a jump carried along with a linked teammate ($04CA = link); $55 = a spinning
jump that drifts with the slot-13 velocity (possibly the wind object).

Tests: generic player handler test 71/71; match replay green; headless run advanced to step 2908
(player movement $49, E1.2.g).
