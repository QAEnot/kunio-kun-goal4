# E3.3.e.1.k notes

## Files
- `src/Game.Core/Start/ClassicMenuScreen5.cs` (new): `Step` (05:8ABE, states 8B6E/8B80, frame tail 8C2D), `Setup`
  (8AD5 with 8D0A), `TeamsFromCursors` (8CC6), 8CEE; 8C73 = 8205 over 05:8C76; 8DBB is an RTS.
- `src/Game.Core/ClassicKickoffSetup.cs` (outside scope, one word): `Palettes` (05:BDB0) is `internal` (BD38 `Faces`
  already was).
- `tests/Game.Core.Tests/Start/MenuScreen5Tests.cs` (new) with `StartRoute` (shared power-on → menus route and the
  far $12 wrapper incl. $F7 = $80 during the call).

## Confirmed (ROM)
- Menu 1's 86AA leads here for $57 bit 6 or 5 ($58/$59 = 02/05).
- 8AD5: cursors $05CA = 0 / $05CB = 6, $80 := 0, $63/$64 := 5, $6D/$05AE := 1, sprite banks $05B8 = 8, $05BB = 9,
  BD38, BDB0, EE9A; players 0/1: speeds/positions hi cleared, action $FF, movement 1, position 05:8B7C; ball
  ($80, $D0) with $04A3 = 0, $04A4 = $80, $04D6 = 0; 8D0A (rendering off, $0693 ← 05:8D61 unless $57 bit 6,
  $06B9 = $5D | $80 with 05:8D66, $06D9 ← text 05:8D69[$5D] (length + 3 bytes), EFAD, rendering on, sound 2).
- 8B80: with $57 bit 5 and $5D = 1, $09 := 0, or $08 once cursor 0 is confirmed (one pad drives both). For
  Y = 0, 1 (X = 2, 3; $05CC = Y): both cursors confirmed → 8BC5; else 817E and EC8F over 05:8BAE (codes 0..8):
  Start 8BC0 (sound $33, 8BC5); A 8BCE (unconfirmed: sound $33, bit 7, 82B0 A = 0); B 8BEB (sound $34; confirmed:
  clear bit 7, 82EF); directions 8C06 (unconfirmed: sound $32, 81DD); then 822A, 828D (A = $0D), EB8C.
- 8BC5: 8CC6 ($052C/$052D = 05:8CFE[cursor & $0F]; $57 bit 5 and $5D = 1 → $052D |= $80), 8CEE (D047, D062,
  $05CC := 0, $59 := 6), then 8C2D.
- 8C2D: 8041 (far $1D), 8014, EE9A, BD38 computed into $66/$67 with $05B9/$05BA restored (stack swap), 8CC6, BDB0,
  D0D5 (bank 05), $06D9 := $3F.

## Tests
- `MenuScreen5MatchesRom`: 2000 far $12 calls match, 10434 NMIs. Route from power-on: menu 1 entry 1 or 2, side and
  low-bit choices, A; routes ending elsewhere drawn again; 0..80 menu 5 frames with random pads 1/2. Paths: fresh
  ($57 bit 6 / bit 5), fade-in, Start, both chosen, one-pad mode, A / A again, B / B on confirmed, move / move on
  confirmed, idle.
- Core 445 passed / 5 skipped.

## Hypotheses
- Menu 5 is the team select of the versus / two-player modes; $052D bit 7 marks the computer team in one-player
  versus.
