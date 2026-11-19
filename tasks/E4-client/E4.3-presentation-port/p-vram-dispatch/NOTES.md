# E4.3.p notes

## Files
- `src/Game.Presentation/Port/ClassicVramDispatch.cs` — port of 07:EFAD..EFE2 (+ the C244/C344 far-call wrapper).
- `tests/Game.Presentation.Tests/Port/VramDispatchTests.cs` — ROM differential test and unsupported-input test.

## Confirmed (ROM differential test, 4800 calls, 30 paths)
- `$58` ≠ 0 or `$59` = 0 → queues (07:EFE5).
- `$59` ∈ 1..4, 6 → match frame work by `$51`: 0 → F0B4, 1 → D61A, ≥ 2 → F340.
- `$59` ∈ {5, 8, $0A} → far `$04` when `$05E8` ≠ 0, otherwise queues; all other `$59` → queues.
- Far `$04`: C346 saves the id byte at `$BFFF` of the mapped bank (06 in the NMI), C350 maps bank 01
  (tbl_C370[8]), body 01:8000 → B0B9, C369 maps the saved bank back. Mapper writes `$8000/$8001` match the ROM
  in order; RAM effects `$F6` (target low byte), `$F7` restored, `$4E` = 6.
- A mutation (mapping bank 05 back instead of the saved bank) makes the test fail.

## Hypotheses
- The NMI always runs with source bank 06 at $8000 (as the CONTEXT convention says); if another bank were
  mapped, C346 would save that bank instead. The port reads 06:BFFF.

## Handoff
- E4.3.n can call `ClassicVramDispatch.Run` as the VRAM step of the NMI chain.
