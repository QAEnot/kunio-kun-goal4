# E1.7.h notes

Files: `src/Game.Core/Screens/HalfTime/ClassicMenuScreen0D.cs`, `tests/.../Screens/ClassicMenuScreen0DTests.cs`;
routing $59 = $0D; `ClassicMenuScreen7.Mark` internal; checker accepts extra NMI-wait PCs and treats ROM
crashes (unsupported opcodes) like hangs.

Confirmed (ROM differential, 3000 states: 2694 compared over all 11 states, 743 entries; 305 exits/NMI
waits skipped, 1 original hang):
- Entry A7A4: $05E1 = max(0, 4 − $0558 / 4) (first available item), condition marks for all 12 players
  (B0A8, vertical buffers $0690..$0692 = 4) flushed one by one (EFAD), the selected name (AD19). The X left
  by the last EFAD (length of the last buffer copied) selects the cursor buffer in AC87.
- States and transitions as in the class summary; B009/B077 change the level nibble of $05D5,player by
  05:B07C[field] (field from the 24-bit mask 05:B084 + 3·player shifted by 2·(11 − slot); field 3 = random
  EE35 & 7), clamped to 0..15; AF5F sets flags (bit 7, bit 6 or bits 4..5) by item.
- ACBD draws a 7-row window and waits (ACFC) for the NMI to take each row: modelled as an immediate EFAD
  flush per row (the D062 convention); these calls are skipped by the oracle check (full NMI).

Shared fixes found here:
- 07:822A (`ClassicHalfTimeMenu.Cursor`) stores X before reading Y: state 8's cursor table is RAM $0301,
  so the Y byte is the X just stored at $0314.
- `ClassicCpuSpace` stack guard narrowed to $01C0-$01FF: SP never went below $C9 in any recorded trace;
  $0100-$0123 is a data buffer (07:D891) read by state 6's cursor table ($0104).
