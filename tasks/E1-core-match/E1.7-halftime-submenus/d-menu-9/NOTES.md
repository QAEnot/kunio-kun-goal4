# E1.7.d notes

Files: `src/Game.Core/Screens/HalfTime/ClassicMenuScreen9.cs`, `tests/.../Screens/ClassicMenuScreen9Tests.cs`; routing $59 = 9.

Confirmed (ROM differential, 3000 states: 2820 compared, 778 entries; 176 exits through D062, 4 PPU fade reads):
- 8953 with NMI/rendering off: marks for the bytes $053E + 05:89FA[x] (tiles $16/$17 by bit 7, $1C shifted
  left by the count in bits 0..1, $1D = count); three decimal numbers $0558/$0557/$0555 (8A11: units $30,
  tens $31, hundreds $32 by repeated subtraction; 8A34: $30 |= $80, $21 = −nonzero digits).
- B8A5: digits $2C..$31 = number of set bits 5..7 of $053E+x (odd x shifted by 2, two per digit),
  $32/$33 = nibbles of $0555, checksum $1C = Σ$2C..$33 & $3F → $35 = bits 2..5, $34 = bits 0..1 | (EE35 & $0C);
  then every digit X = 7..0 and 9 += 05:B9C4[(X & 7) | (EE35 & $0C) · 2], & $0F. Copied to $046E..$0477
  and drawn as 3 + 3 + 4 digits through $0693 (EFAD).
- States: 0 fade-in, 1 pad 1 A/B/Select/Start → sound $33, D047/D062, $59 := 4; 2 = RTS.

Hypothesis: the password screen ($053E+ = per-player progress bits, $0555 = progress counter).
