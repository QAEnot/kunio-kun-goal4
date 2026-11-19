# E4.3.b notes

## Files
- `src/Game.Presentation/Port/ClassicNmiFrame.cs` — port of 07:FBBB..FCD8 (variants FBDF and FC3D) and C308/C368.
- `tests/Game.Presentation.Tests/Port/NmiFrameTests.cs` — ROM differential test up to the RTI (`StopAt = FCD8`).
- `src/Game.Presentation/Port/ClassicVramDispatch.cs` (E4.3.p, same author) — new overload with the mapped source
  bank: far call `$04` saves `$BFFF` of the bank the NMI interrupted, not always bank 06 (see below).

## Confirmed (ROM differential test)
`07:FBBB: 6600 ROM calls match (RAM, PPU/mapper writes and 14881 APU writes)`; paths FBDF/FC3D × interrupted bank
06/03, far `$04` under both banks, APU writes present.
- FBBB-FBC8: `$4F` bit 7 and 6 → FC3D; exactly one of them → FBDF; none → FBCB (wait NMI, throws, not ported).
- Saved on entry: `$4E`, the id byte `$BFFF` of the interrupted bank, `$0C`, `$0D` (FBE4-FBF0 / FC42-FC4E).
- Order: EE5A (`$2003` := 0, `$4014` := 2), EFAD, CHR R0/R1 := `$05BC/$05BD`, (FC3D) R5 := `$05BB`, `$2002` read,
  `$2005` := `$EC`, `$EE`, `$4C` bits 0/1 := `$ED`/`$EF` bit 0 → `$2000` (scratch `$0C` holds the bits),
  (FC3D) `$55` := 0, `$C000/$C001/$E001` := `$B8`, weather D993, D891, DB78, DA81, DCB1; C308 sound (bank 00, 00:8183,
  back to the saved bank), `$51`++, restore `$0D`, `$0C`, EED3(saved bank), `$4E` and `$8000` := saved `$4E`.
- C346 (far call) and C308 read `$BFFF` of whatever bank is mapped, so with bank 03 interrupted they restore
  bank 03. A mutation (dispatcher told bank 06 while bank 03 is mapped) makes the test fail.
- The oracle logs OAM DMA as `$4014` plus 256 `$2004` writes; the test checks those are RAM page 2 and drops them,
  as `PpuBus.OamDma` logs only `$4014`.

## Hypotheses
- None new. Which banks the NMI really interrupts in play is a question for E4.3.n (Core runs with bank 06; other
  banks occur only inside far calls).

## Handoff
- E4.3.n: `ClassicNmiFrame.Run(ram, rom, bus, apu, 6)`. The sound driver runs inside: pass `apu: null` and skip
  Core's own NMI sound update, or the other way round, so that `$0700..$07FF` advances once.
