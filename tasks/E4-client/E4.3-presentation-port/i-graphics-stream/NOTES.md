# E4.3.i — Graphics streaming into the queues

## Files changed

- `src/Game.Presentation/Port/ClassicGraphicsStream.cs`: native 07:DE47 and internal 07:E15B helper.
- `tests/Game.Presentation.Tests/Port/GraphicsStreamTests.cs`: random/capture differential comparisons, actual ROM branch observation, unsupported-input and argument tests.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

- DE47-DE4E saves the current source bank ID from $BFFF, then maps $05F3 via EED3. E14E-E152 restores the saved bank through EED3. The public port follows the card's entry mapping (physical banks 12/13, source bank 06), reading the restore ID from 06:BFFF. ClassicBanks.SwitchPrg records every MMC3 write; final $4E is 6. No direct PPU writes occur.
- DE51-DED0 refreshes six HUD tiles only for sub-screen $59=2 or 6. Wind direction selects fixed-bank E153..E15A through $05FE>>5; nonzero strength adds $8F, while zero strength writes $0F to both wind tiles. Clock digits use $80 offsets and separator $4F. With zero main time and nonzero loss time, the four clock tiles instead become $4E,$4E,$80,$4D in ascending RAM order.
- DED3-DF31 computes the high byte of camera X minus its copy (with borrow), stores it in $1D and selects the column-crossing path by its sign. Low-byte comparisons use 6502 negative flags after byte subtraction, not mathematical comparisons. No crossing restores the PRG bank immediately after the HUD/scratch work.
- The forward path uses old camera low +8 with carry into high. The other path at DF24-DF31 uses **ADC #$FF then ADC #0**, not a 16-bit subtraction: old low nonzero increments the high byte. This original operation order is preserved despite its surprising appearance.
- DF33-DF40 writes the tile-column index to $058E and $1E, and index+$80 to $058D. DF43-DFA9 traverses the map pointer $40/$41, selecting puddle variants through E15B, and fills **26** top tiles at $0142-$015B and **16** bottom tiles at $015C-$016B. The top row-pointer index starts at 4; the bottom starts at 0 after adding 4 to the page. All pointer and index scratch writes are retained. $05AB bit 7 is then set.
- DFB3-E032 performs attribute work only for odd column indexes. It derives neighbouring pages differently for each direction, preserves $1E/$1F/$20/$21/$22/$27, and swaps $CC/$33 masks according to column bit 1.
- E034-E114 reads the mapped bank's table 801C+2*$05E5, then merges two neighbouring attribute streams into $059A-$05A0 (7 bytes, offset increment before read) and $05A1-$05A4 (4 bytes, increment after read). It repeatedly invokes E15B for page-dependent puddle selection, preserving final $28/$29.
- E116-E144 generates matching attribute addresses at $058F-$0595 from $22+$C8 and at $0596-$0599 from $22+$C0, stride 8 with byte wrap; final $25 is observable. E146-E14B sets $05AB bit 6.
- E15B-E16F clears $28, copies $05F1 to $29, then shifts $29 at least once while decrementing byte Y until negative. The final shifted-out bit selects $28=$10 versus zero. This loop is preserved instead of replacing scratch state with a bit-test formula.

## Input evidence / scope

- Random inputs use field PRG banks 1/2 from the verified 05:BCCE/BCE6/BCFE records (see ClassicSecondHalfSetup). Map pointer $40/$41 is loaded from 01:8014, as 07:E7D9 / ClassicMatchFlow.FieldMap does. Bank 1's four map entries and bank 2's map zero are covered.
- Old camera X ranges over 16..$02EF; new X differs by -16..16. This exercises no crossing, both directions, byte boundaries, odd/even columns and both attribute masks within valid field table pages. All other RAM starts random; clocks/wind/sub-screen values are additionally selected to force each HUD path. No UnknownRead is tolerated.
- All **32** available `research/traces/*.csv.start.txt` are also loaded with CaptureStart.Load and compared unmodified, with the card's source-bank-06 entry mapping.
- The entry API assumes source bank 06 at call time. A host calling from a different bank would need a separately specified entry-mapping contract; the current card requires banks 12/13 only.
- Field bank values outside 0..6 are unsupported (`NotSupportedException` before switching). EED3's verified-bank mismatch loop is not emulated. Indirect map pointers reaching stack/I/O/PRG RAM throw through ClassicCpuSpace. Tests explicitly exercise bank 7/$FF and pointers $01C0/$2000/$6000. No hanging state was found in the supported table/page ranges.

## Branch coverage / verification

- Independent executions of the original NesBus/Cpu6502 record the actual next PC for each conditional instruction. The asserted set contains **both outcomes of all 23 conditional branches in DE47/E15B (46 outcomes)**, plus the valid not-taken outcome of EED3's mismatch branch EEFE. The taken mismatch branch loops forever on an invalid bank identity and is excluded from supported verified-ROM inputs.
- Filtered `GraphicsStreamTests` Release: **8 passed, 0 failed, 0 skipped**.
- `MatchesRom`: **5,000 complete SubroutineRunner calls**, banks 12/13; every call compares all non-stack RAM using PortTestKit and ordered mapper writes. An additional 5,000 independent oracle executions collect branch evidence.
- `CaptureStartsMatchRom`: **32 complete calls** on original capture RAM, all match, no skips. Total differential comparisons: **5,032**.
- Whole `Game.Presentation.Tests` Release: **75 passed, 0 failed, 0 skipped**.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.

## Hypotheses / Handoff

No guessed tables or formulas. This task establishes complete-call RAM and mapper-write equivalence within the recorded entry-mapping contract; final upload/raster timing remains presentation integration work. Shared PpuBus/ClassicBanks/PortTestKit and Core files were not modified. The coordinator may fold these findings into PRESENTATION.md / RESEARCH_LOG.md.

Suggested next independent Codex leaf: E4.3.j (field name tables after a screen change).

## Done when

- [x] ROM tests ran and printed recorded call counts; all capture sidecars compared.
- [x] All supported branch outcomes asserted from original CPU execution.
- [x] Unsupported banks and pointers throw with dedicated tests.
- [x] Whole touched test project and task validation pass.
- [x] Files, evidence, input limits, results and handoff recorded; private inputs stay uncommitted.
- [x] Task done and owner cleared.
