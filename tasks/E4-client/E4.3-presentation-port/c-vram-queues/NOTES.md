# E4.3.c notes

## Files
- `src/Game.Presentation/Port/ClassicVramUpload.cs`: `Queues` (07:EFE5..F0B3), `Frame1Hud` (07:D61A..D6CE with
  07:D6CF), `Frame2` (07:F340..F3A4).
- `tests/Game.Presentation.Tests/Port/VramUploadTests.cs`.

## Confirmed findings (ROM differential tests)
- Queue order attribute → graphics → palette; each: `$4C = ($4C & $FB) | bit`, `$2000`, bit byte := 0, `$2002`,
  `$2006` hi/lo, data, head := `$FF` (EFE5-F01F, F022-F05C, F064-F0B0).
- **Length 0 writes 256 bytes** (DEY wraps before BNE), reading RAM past the buffer; Core's `ClassicVramFlush`
  gives the same RAM (it does not touch the PPU).
- Length ≥ `$21`: `BCS` back to the head write → endless loop (throws in the port, like Core).
- The palette queue at `$3Fxx` ends with `$2006` = `$3F`, `$00`, `$00`, `$00` (F09E-F0AB; two extra writes of A = 0).
- D61A: only when `$59 = $5A` and `$59` ∈ {2, 6}. Bit 5 of `$05AB`: `$2A61` ← `$0696`, then six D6CF calls with X = 1;
  bit 4: `$2A74` ← `$06B9`, then six calls with X = `$24`. D6CF always reads `$0696,X` (for the graphics row that is
  `$06BA..`). Then `$2006 := 0`, and finally `$05AB &= $CF` (also when neither bit was set).
- F340: any queue pending → `JMP EFE5`. Otherwise `$59 ≠ $5A` → nothing; `$59` 2/6 → six HUD tiles X = 5..0 to
  `$2A2D`; then footprints X = `$05F0`−1 .. 0 (DEX/BPL), `$05F0 := 0`. Counts above `$81` write one footprint.

## Verification
- `QueuesMatchRom`: 3000 ROM calls, 11 paths (each queue empty / sent / length 0; palette `$3Fxx` reset / other);
  RAM side equals `ClassicVramFlush` for `$0690..$06FF` and `$4C`.
- `Frame1HudMatchesRom`: 2400 calls, 7 paths (`$59` 0..7, copy equal/different, both rows on/off).
- `Frame2MatchesRom`: 3200 calls, 6 paths (pending, copy differs, HUD/no HUD, footprints 0..4).
- `LargeFootprintCountsMatchRom`: counts `$7F, $80, $81, $82, $C0, $FF`.
- `LongQueueThrows`: length `$21` on each queue, through `Queues` and `Frame2`.
- Whole Presentation project: see commit.

## Hypotheses
- None new. Which frame of the step calls which body is E4.3.p (dispatcher 07:EFAD).

## Handoff
- E4.3.p: call `Queues` / `Frame1Hud` / `Frame2` from the dispatcher by `$51`.
- E4.3.n: the frame sink's `VramUpload` and wait-kind NMI paths call `Queues` (direct 07:EFAD calls in menus go
  through the dispatcher's non-match branch, E4.3.p).
