# E1.7.a survey notes

far $12 = 05:8055: `LDA $59 / JSR C053 (= EC8F)` with the table 05:805A indexed by $59 (all menu
screens of the game, not only half time); every entry is `JSR handler / JMP 807A (RTS)`.
Half-time option table 05:92BF (two bytes per option, second when $57 bit 7 is clear):
`07 07 0D FF 00 80 08 08 09 FF 0A FF 0B 0B` → sub-screens 7, 8, 9 (→ $0F when $054A bit 7 is clear),
$0A, $0B, $0D. Screen numbers for E828: 05:816E[$59].

Reachable code per sub-screen (`python research/tools/asm.py reach 05 <addr>`, follows the
$05C9 state tables; "new" = not shared with the ported menu 4):

| $59 | handler | instructions | new | state tables |
| --- | --- | --- | --- | --- |
| 7 | 97F5 | 994 | 793 | 9820 (6) + per-state button tables |
| 8 | A0E0 | 364 | 246 | A0F0 (2), 919A figures |
| 9 | 8893 | 298 | 245 | 88A8 (3) |
| $0A | A281 | 385 | 244 | A291 (2), 919A |
| $0B | A576 | 450 | 186 | A589 (2), 919A, A623 (9) |
| $0D | A778 | 1137 | 913 | A78E (11) + 8 sub-tables |
| $0F | B47C | 895 | 731 | B494 (3), B501 (7), A291, 919A |

Fixed-bank calls: C002 sound, C00B EE9A, C011/C017/C01D/C01A/C014 (NMI/rendering shadows),
C044/C04A fade-out (D047/D062), C059 fade-in, C05C fade step, C062 EF54, C065 EB8C, C068 E828,
C06B = 07:EFAD (immediate VRAM flush of the buffers $0693/$06B6/$06D9; ported as
`ClassicVramFlush` for the $58 != 0 path).

Verification recipe (used for menu 7): far $12 through the oracle (`Ppu = true`, `NmiOnWaitLoop`),
random RAM with $58 = 2, VRAM buffer heads = $FF, $F4 < $10, no Start; exits through 9D90 (D062
needs full NMIs) are skipped by `expected[$59] == 4`; ECA9's NMI (mode $4F = 0) is modelled and compared.

Found while porting menu 7: 05:81DD adds the carry of the second ASL (bit 6 of the cursor) — fixed
in `ClassicHalfTimeMenu.MoveCursor` (menu 4 never had cursors ≥ $40 there).
