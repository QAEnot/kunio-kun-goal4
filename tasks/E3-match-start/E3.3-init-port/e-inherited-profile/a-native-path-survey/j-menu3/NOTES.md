# E3.3.e.1.j notes

## Files
- `src/Game.Core/Start/ClassicMenuScreen3.cs` (new): `Step` (05:8DBC, states 8DFD/8E08, display 8E32), `Setup`
  (8DD0) with 8E3C, 8F79, BE9F, BEFA; objects 8EE5/8EFF with 8F10, 8F40, 8FCF; 8F73; 801E (far $06).
- `src/Game.Core/Screens/HalfTime/ClassicMenuScreen8.cs` (outside scope, one word): `Copy` (BE34) is `internal`.
- `tests/Game.Core.Tests/Start/MenuScreen3Tests.cs` (new); `MenuScreen2Tests.cs` (route helpers made internal and
  `ToMenu2` split out; `Step` dispatches subs 1..3; its own results unchanged: same 2000 calls and paths).

## Confirmed (ROM)
- Far $12 sub 3 = 8097 → 8DBC; menu 2 leaves to it ($59 := 3 in 8885).
- 8DBC: fresh 80DF + 8DD0; EC8F over 05:8DCC: 0 8DFD, 1 8E08.
- 8DFD: $05B2 bit 7 → $05C9++; 8E32. 8E08: fade running → 8E32; fade-out done ($05B2 bits 7+6) → 8F73
  ($59 := 4) and RTS (nothing drawn); faded in: Start → sound $33, D047; else every 16th frame ($0300 & $0F = 0)
  $05D2-- and when it goes negative D047. Then 8E32.
- 8E32: objects $0C, 0, 1, 3 (05:8EFB): 8EFF + EB8C each; 8014 (far $14); D073.
- 8EFF: EC8F over 05:8F05 by $0459,X & $7F, five entries: 0 RTS, 1 8F10, 2..4 8F40.
  - 8F10: object X copies X−2's X/Y/Z (lo, hi) and animation + 1 (object 3 follows object 1).
  - 8F40: first call $0459 |= $80, $87/$94 := 0; 8FCF ($30/$31 = word 05:8FE0 = $8FE2, CEBD animation script; the
    walk scripts loop with $FE, $32/$33 not set); $03E8/$03F6 = 05:8F6D[2(m−2)]; 801E = far $06 (06:8000 → 9B95,
    `ClassicMotionIntegrator.Integrate`).
- 8DD0: sprite banks $28..$2B, EE9A, $055D/$055F := 0, $05D2 := $38, 8E3C, 8F79, sound 8.
- 8E3C: per team (0, 1): $05AE+i = 05:8EC3[team], animation of objects $0C/0 = 05:8EB3[team]; for the four objects
  $61,Y := 6 and positions 05:8ED5[4i]; $045C := 1; $045A/$05B0/$05B1 = 05:8EA4[3 · $0529].
- 8F79: ECA9, EE71, ECC1; $05AC/$05AD = 05:8FAF[2 · team], $05BD = 05:8FB0[...] (last team wins); BE9F (team X = 1, 0:
  9 rows × 7 bytes from CHR 05:BEDA[team] to $20E5/$20F4), BEFA (2 × 24 from CHR 05:BF20[$0529] to $2044); ECCB,
  EE65.
- $0529 (опция_материк) writers: 05:B9C4 (BB47's environment init, 05:BA8E[(team 1 & $0F) >> 2]), 05:9601 (option
  screen, cursor & 3), 05:B4CD (= 4). The tables 8EA4/BF20 have five entries.

## Tests (ROM, far $12, banks 12/13)
- `MenuScreen3MatchesRom`: 2000 calls match, 504 NMIs, $0529 values 0..3 (from the chosen team). Route from power-on
  through menus 1, E (ROM), 2 (random cursor moves, A until a team is taken), then 0..1000 Core frames of menu 3
  (an eighth run to the frame where the count ends). Paths: fresh, fade-in running/done, fade running, Start, count,
  count ends, wait, leave (8F73).
- Full solution: Core 442/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Hypotheses
- Menu 3 is the match-up screen (two team names, the opponent region $0529 text, figures walking in); it leaves
  after Start or about 15 s.

## Handoff
- $0529 = 4 (B4CD) is not reached by this route; covered only by the same code path with another table row.
