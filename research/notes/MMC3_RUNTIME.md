# MMC3 runtime evidence

Scope and file identities: [TRACE_QUALITY.md](TRACE_QUALITY.md). All offsets
include the 16-byte header unless labeled PRG-relative. Status applies to the
recorded interval only. Every original bus write is retained in the generated
*.analysis.json reports, with CSV line, frame, PC and physical source location.

## Warm RESET sequence (Confirmed)

Input: reset-473b203e4480.csv. Writing instruction locations below are bank 15.

| CSV line | Frame | CPU PC | Bank offset / file offset | Address = value (hex) | Known mapping after ($8000,$A000,$C000,$E000) |
| --- | --- | --- | --- | --- | --- |
| 99645 | 12 | $EEDC | 0x0EDC / 0x1EEEC | $8000 = $07 | ?,?,14,15 |
| 99651 | 12 | $EEE6 | 0x0EE6 / 0x1EEF6 | $8001 = $0D | ?,13,14,15 |
| 99656 | 12 | $EEEE | 0x0EEE / 0x1EEFE | $8000 = $06 | ?,13,14,15 |
| 99660 | 12 | $EEF5 | 0x0EF5 / 0x1EF05 | $8001 = $0C | 12,13,14,15 |
| 99673 | 12 | $FDE8 | 0x1DE8 / 0x1FDF8 | $A000 = $00 | 12,13,14,15 |
| 100848 | 12 | $EEDC | 0x0EDC / 0x1EEEC | $8000 = $07 | 12,13,14,15 |
| 100854 | 12 | $EEE6 | 0x0EE6 / 0x1EEF6 | $8001 = $0D | 12,13,14,15 |
| 100859 | 12 | $EEEE | 0x0EEE / 0x1EEFE | $8000 = $06 | 12,13,14,15 |
| 100863 | 12 | $EEF5 | 0x0EF5 / 0x1EF05 | $8001 = $0C | 12,13,14,15 |

ROM instruction evidence: $EEDC/$EEEE/$FDE8 use absolute STA; $EEE6/$EEF5
use STA $8001, as listed in BOOT_ANALYSIS.md. Trace values agree with A.
Register aliases decode as address & $E001; low six PRG register bits are masked
to the actual ROM bank count. No MMC3 power-on defaults are assumed.

Confirmed: nine mapper writes, but zero **proven changed-window events** in
this excerpt. The first assignments establish previously Unknown R6/R7; later
writes repeat 12/13. They may have changed preexisting hardware state, which
the trace does not establish. PRG initialization is not the same count as bank
switching. $A000 changes mirroring control, not PRG mapping.

## Runtime excerpts (Confirmed)

- capture-a.csv: 70 writes, 26 changed-window events. First proven switch at
  line 1089, frame 1155, PC $EEE6 (bank 15/file 0x1EEF6): $8001=$07 changes
  $A000 window bank 13 -> 7 while R6 remains 12.
- boot.csv: 219 writes, 58 changed-window events. First at line 628, frame 197,
  same PC/location: $8001=$05 changes $A000 window bank 1 -> 5, R6=0.
- All proven events change one window in these data. Register selections,
  redundant values and unknown-to-known assignments are excluded. The analyzer
  also supports mode changes swapping two windows and reports both windows.
- No $C000/$C001/$E000/$E001 writes or IRQ entry PCs occur in the supplied
  intervals. IRQ setup in other game states remains Unknown.

## Resolved $FE0D -> $C3D4 (Confirmed for this warm reset)

Adjacent exec events: line 100819, instruction 97045, PC $FE0D, bank 15,
bank offset 0x1E0D, file 0x1FE1D (`4C D4 C3`), followed by line 100820,
instruction 97046, PC $C3D4. State is mode=0, R6=12, R7=13. Destination is
bank 14, bank offset 0x03D4, PRG offset 0x1C3D4, file 0x1C3E4; this agrees
with the emulator's observed pc_prg_offset. No guess about a switchable bank
is needed at this point. Other runs may arrive with different mapper state.
