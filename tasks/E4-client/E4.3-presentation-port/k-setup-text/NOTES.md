# E4.3.k — Field setup name-table text

## Files changed

- `src/Game.Presentation/Port/ClassicSetupText.cs`: native 03:A995 port with private A9A9, Aadc and Ab01 helpers.
- `tests/Game.Presentation.Tests/Port/SetupTextTests.cs`: random complete-call ROM comparison, actual ROM branch observation, unsupported-pointer and argument tests.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

- Despite the card's queue terminology, 03:A995 writes **directly to PPU $2000/$2006/$2007**, not upload queues. It clears $4C bit 2, writes $2000, and processes sides X=0 and X=1 in order.
- AADC-AB00 loads the team-directory pointer from fixed-bank C000/C001 (C080 in the verified ROM). Team low nibble $052C+X selects a name-record pointer into $2E/$2F. The same team index selects a metadata-record pointer from bank-03 AD4F into $32/$33. All intermediate scratch writes are retained.
- A9AC-A9CD selects the player: without $57 bit 5, $0532+X; with bit 5, either $053C+X for the opposite slot parity or ($05CC & $7F)>>1 for the matching parity. AB4B..AB56 contains twelve five-byte name offsets. A9CF-A9EE adds the selected name offset and twice the player index to the two pointers, preserving low-byte carries.
- AB01-AB38 first fills five upper-row bytes $1C..$20 with $FA, then decodes five name bytes. Values <$50 use upper tile $FB and lower tile value+$80; $50..$7F use upper $FC and lower value+$50; >=$80 retain upper $FA and copy the value to the lower row $21..$25. $2B ends with the fifth lower tile. AB3A-AB48 reads metadata to $26, writes $27=$26+1 with byte wrap, and reads the second byte to $28.
- A9F3-AAD8 uploads six PPU blocks per side, each with a $2002 latch reset, $2A address high and a table-driven low address from AB57..AB62. These contain the five upper tiles, five lower tiles, mode/team marker plus two metadata tiles, the remaining metadata tile, two control-label tiles (and $DC only outside bit-5 mode), then fixed tiles $0C/$0D.
- Marker selection AA35-AA4F: bit-5 mode writes $FF; otherwise a negative team byte writes $4C, and a nonnegative team byte writes X+$3E.
- Control-label selection AA7F-AAB4 uses $0650+X outside bit-5 mode. In bit-5 mode it selects X+10 on opposite parity or ($05CC & $7F) on matching parity. Bits $30 choose one of four two-byte labels from AB80..AB87.
- No mapper/PRG bank switch occurs in this target routine. It executes with source bank 03 at $8000-$BFFF and fixed bank 07 above $C000. The far-call wrapper's effects belong to the caller and are not applied by this target port.

## Input evidence / limitations

- Random cases select all 16 team IDs (fixed C080 and bank-03 AD4F directories), both team sign states, player indexes 0..11 (AB4B..AB56), alternate player indexes 0..11 and selected slots 0..23 with either sign bit. Other RAM starts random, including mode/control bits and PPUCTRL.
- All table data remains in the ROM; no name/glyph assets are embedded in source. Inputs outside the documented team/player table ranges are not established by these differential cases.
- Indirect pointers reaching CPU stack/I/O/PRG RAM throw through ClassicCpuSpace. Dedicated synthetic-PRG tests exercise $01C0/$2000/$6000 by changing only a synthetic C000 pointer; no private ROM bytes are copied or modified. No hanging inputs exist in the supported bounded loops.

## Branch coverage / verification

- Independent NesBus/Cpu6502 executions observe actual conditional next-PC outcomes. The asserted set contains **both outcomes of all 15 branches (30 outcomes)**; no unreachable outcome needs exclusion.
- Filtered `SetupTextTests` Release: **5 passed, 0 failed, 0 skipped**.
- `MatchesRom`: **4,000 complete SubroutineRunner calls**, PPU enabled, physical banks 6/7. Every call compares all non-stack RAM with PortTestKit, asserts UnknownRead=false and compares every PPU/mapper write in order. Total matching writes: **248,072** (all PPU; mapper list empty).
- Additional coverage executions: **512**. All 16 team IDs and all twelve player offsets are asserted present.
- Whole `Game.Presentation.Tests` Release: **87 passed, 0 failed, 0 skipped**.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.

## Hypotheses / Handoff

No guessed tables, addresses or tile values. The role of the metadata bytes as display labels follows their observed placement; deeper semantic naming is not required by this literal port. Final visual integration remains a separate task. E4.3.n should call this target with source bank 03 after applying the far-call wrapper effects. Shared helpers and Core were not modified. The coordinator may fold the direct-PPU finding into PRESENTATION.md / RESEARCH_LOG.md and clarify the card's queue wording.

Suggested next independent Codex leaf: E4.3.l (compressed name-table decoder).

## Done when

- [x] ROM comparison ran and printed its count; no skipped tests.
- [x] All branch outcomes asserted from original CPU execution.
- [x] Unsupported indirect pointers throw and have dedicated tests.
- [x] Whole touched project and task validation pass.
- [x] Files, confirmed findings, limitations, verification and handoff recorded; private inputs uncommitted.
- [x] Status done and owner cleared.
