# E4.3.d notes

## Files
- `src/Game.Presentation/Port/ClassicFieldColumns.cs`: `Run(ram, bus)` = 07:F0CE..F165.
- `tests/Game.Presentation.Tests/Port/FieldColumnsTests.cs`.

## Confirmed findings (ROM differential test)
- F0CE-F0D4: `$4C |= $04` (VRAM increment 32) and `$2000`; the flag is not cleared afterwards (the next PPUCTRL
  writer decides).
- Column 1: `$2006` = `$20`, `$058D`; 26 bytes `$0142..$015B` (F0E5-F0F1). Column 2: `$2006` = `$28`, `$058E`; 16 bytes
  `$015C..$016B` (F101-F10D). Both buffers are in the stack page, used as data.
- `$05AB &= $7F` (F10F-F114); with bit 6: seven attribute bytes `$23`/`$058F+X` ← `$059A+X` (X = 0..6), then four
  `$2B`/`$0596+X` ← `$05A1+X` (X = 0..3); always `$05AB &= $BF` at the end (F15D-F162). The routine does not test
  bit 7 itself (the dispatcher F0B4 does).
- No loop count or index depends on data, so there is no hanging input (the card's `NotSupportedException` item
  does not apply).

## Verification
- `FieldColumnsTests.MatchesRom`: 3000 ROM calls, PPU writes and all RAM equal; paths "attributes" and
  "columns only" both taken (also 300 calls with bit 7 clear).
- Whole Presentation project: 54 passed.

## Hypotheses
- None.

## Handoff
- E4.3.w (dispatcher F0B4): call `ClassicFieldColumns.Run` when `$05AB` bit 7 is set.
