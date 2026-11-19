# E4.3.q notes

## Files
- `src/Game.Presentation/Port/ClassicFootprints.cs` — port of 01:B0B9..B4D1.
- `tests/Game.Presentation.Tests/Port/FootprintsTests.cs` — ROM differential test and table-overrun test.

## Confirmed (ROM differential test, 4000 calls, every path)
- B0B9: returns at once when `$5C` is negative or `$05E8` = 0.
- `$05E8` = 1 → B0CA "columns": PPUCTRL `$4C |= 4` (+32 increment). Per pass: column table from B180 by
  `$05ED & 1` (B184 or B2EC, pointer kept in `$40/$41`), strip pointer by `$05E9` into `$0C/$0D`, 18 bytes to
  `$05EB:$05EA` (only 4 when `$05EB` = $24 and 4 ≤ `$05EA` < $1C: B0F4-B106). Passes repeat while `$05EA` is odd
  after its increment, so an even start writes two columns.
  After: `$05EA` ≥ $20 wraps to 0 and flips name table $20↔$24; `$05E9` ≥ $12 resets to 0, increments `$05ED`
  and moves `$05EA` back by $14 (with a name-table flip on borrow).
- other `$05E8` → B430 "blocks": PPUCTRL `$4C &= $FB` (+1). Pointer B4D2[`$05E9` & $7F] to 8 low address bytes,
  high bytes from B4EC (`24 25 20 20 20 21 21 21`). Each writes a 2×2 tile block from `$0620 + x`, x = 0 or 8 by
  bit 7 of `$05E9`, +4 when bits 1 and 6 of the address byte differ. Then the index advances (wraps at $0D,
  keeping bit 7) and bit 7 toggles.
- Table ends: column entry $12 is $7060 / $7262 (PRG RAM), block entry $0D is $2524 (I/O). The game keeps the
  indices inside (B14C, B4BD); the port throws `NotSupportedException` there (`TableOverrunsThrow`).

Run: `01:B0B9: 4000 ROM calls match (PPU writes and RAM)`, 20 paths asserted. A mutation (a 5-byte short strip
instead of 4) makes the test fail.

## Hypotheses
- The name `footprint_ppu_hi` for `$05E8` comes from the source listing; what the two modes draw on screen (menu
  picture scroll-in and tile blocks) is not yet confirmed visually. E4.3.p will show it.

## Handoff
- E4.3.p calls this with `ClassicCpuSpace.FarCallEffects(ram, rom, 4)` before `ClassicFootprints.Run`.
