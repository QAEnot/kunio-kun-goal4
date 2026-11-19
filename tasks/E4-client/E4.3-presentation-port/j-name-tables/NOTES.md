# E4.3.j — Field name tables after a screen change

## Files changed

- `src/Game.Presentation/Port/ClassicFieldNameTables.cs`: native E3D9 port with private helpers named E15B, E481, E4AF, E52A, E538 and E5A1.
- `tests/Game.Presentation.Tests/Port/FieldNameTablesTests.cs`: complete-call differential comparison, actual ROM branch observation and unsupported-input/argument tests.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

- E3D9-E3E0 saves the entry bank ID at $BFFF and maps field source bank $05F3. The card specifies source bank 06 (physical 12/13) on entry, so the port reads the saved ID from 06:BFFF. E47C-E480 restores it via ClassicBanks.SwitchPrg; both switches preserve the ordered MMC3 writes and final $4E=6.
- E3E3-E3E9 clears $4C bit 2 (PPUCTRL increment becomes 1) and writes $2000. Rendering is already off at entry; this routine does not change PPUMASK.
- E3EC-E3F9 loads the mapped field bank's map pointer from 8014+2*$05E5 into $2C/$2D. E3FB-E403 derives the starting tile column from camera $EC>>3 and stores $1C/$1F.
- E481-E4AE stores the requested field page at $22 and invokes E15B twice, selecting that page and its neighbour through the puddle bitmask $05F1. Selected page pointers go to $2E/$2F and $30/$31; all helper scratch outputs ($22/$28/$29) are preserved.
- E4AF-E529 writes 32 tiles for each row: 30 rows at destination high $20, then 16 rows at high $28 with field page +4. Each row starts from the first page; when the low five bits of $1F wrap, it subtracts $20, resets the PPU address through E52A, and switches to the adjacent page. End-of-row wrap, row advancement and carry into $20 are preserved. Scratch $1E/$1F/$20/$21/$32..$35 is updated exactly as in the ROM.
- E52A-E537 reads $2002 to reset the address latch and writes $20 then $1F to $2006. The port performs the reads as well as recording writes.
- E432-E44E selects attribute tables from 801C+2*$05E5 and computes the starting attribute address low as ($EC>>5)+$C0. E538-E5A0 writes eight bytes per row for eight rows at high $23, then four rows at high $2B (page +4). It switches source pages and resets the destination on eight-column wrap, preserving intermediate scratch bytes and at-least-once loop behaviour.
- E5A1-E607 appends the HUD: 224 fixed-bank table bytes E610..E6EF at $2A00, 224 copies of $0F at $2AE0, 32 copies of $AA at $2BE0, then eight table bytes E608..E60F overwriting the first eight attributes at $2BE0. Every block starts with a $2002 latch reset and a two-byte $2006 address.
- A complete supported call writes **2,056 PPU data bytes**: 1,472 field tiles, 96 field attributes and 488 HUD/attribute bytes. Extra $2006 writes depend on the starting columns and page wraps. No tables or assets are embedded in source.

## Input evidence / limitations

- Random cases use field banks 1/2 from the verified 05:BCCE/BCE6/BCFE records, bank-1 map indexes 0..3 and bank-2 map zero. Camera high pages 0..2 keep both adjacent pages and their +4 bottom pages inside the eight-page field tables. Camera low spans all 256 values, covering all 32 tile and eight attribute starting columns. Other RAM, PPUCTRL and puddle masks are random.
- Field source banks outside 0..6 throw `NotSupportedException`. The unsupported EED3 bank-identity mismatch loop is not emulated. Table pointers reaching CPU stack/I/O/PRG RAM throw through the existing ClassicCpuSpace helper; dedicated synthetic-PRG cases cover $01C0/$2000/$6000 without reading or modifying private ROM data.
- The entry-mapping contract is bank 06 as requested by the card. Other entry mappings or invalid field tables are not established by this task. No hanging input exists in the supported bounded table/row ranges.

## Branch coverage / verification

- Independent NesBus/Cpu6502 runs observe actual conditional next-PC outcomes in the ROM. The asserted set includes **both outcomes of all 14 loader/helper branches (28 outcomes)** plus EED3's valid not-taken mismatch branch at EEFE. The mismatch-taken branch loops indefinitely on an invalid bank identity and is outside the verified-ROM inputs.
- Filtered `FieldNameTablesTests` Release: **7 passed, 0 failed, 0 skipped**.
- `MatchesRom`: **2,000 complete SubroutineRunner calls** with PPU modelling and banks 12/13. All non-stack RAM and **4,597,968 ordered PPU/mapper writes** match. UnknownRead is false for every call. Calls take milliseconds, so the card's 300-case fallback is not used.
- Additional coverage executions: **256**, spanning all camera low bytes and both field banks.
- Whole `Game.Presentation.Tests` Release: **82 passed, 0 failed, 0 skipped**.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.

## Hypotheses / Handoff

No guessed tables, addresses or formulas. Complete-call RAM and ordered register writes are established; final raster/scene integration remains a separate verification step. The host must supply the existing PpuBus and call with rendering off and source bank 06 mapped. Shared helpers, Core and other task files were not changed. The coordinator may fold these findings into PRESENTATION.md / RESEARCH_LOG.md.

Suggested next independent Codex leaf: E4.3.k (field setup name-table text).

## Done when

- [x] ROM comparison ran with printed counts; all 2,000 required cases completed.
- [x] All supported branch outcomes asserted from original CPU execution.
- [x] Unsupported banks/pointers throw and have dedicated tests.
- [x] Whole touched test project and task validator pass.
- [x] Files, evidence, limits, verification and handoff recorded; private inputs uncommitted.
- [x] Status done and owner cleared.
