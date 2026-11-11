# First Mesen capture review — 2026-11-07

Status refers to the supplied files, not all possible game sessions. CSV line
numbers include the header as line 1. Original captures were not modified.
No metadata.txt was supplied: emulator settings, input, reset method and exact
ROM identity of the running session remain Unknown. Observed instruction/store
bytes are consistent with the local reference ROM; this is not a hash proof
of the emulated image.

## Capture integrity and coverage

| File | SHA-256 | Exec events | Write events | Frames |
| --- | --- | --- | --- | --- |
| capture-a.csv | `df08c882e886fbba9ba1c057da7d43c37cdbc346d8a6e56842bad120ff6542da` | 10000 | 1265 | 1155–1156 |
| capture.csv | `ceba857323f758a20efb0afe1562c4b8df288b4fa219378e8fba45717a1d850f` | 100000 | 13750 | 2517–2528 |

Confirmed: both pass read_trace validation, end with newline, have sequential
exec instruction IDs starting at 1, and no frame regressions. Write events
retain their preceding exec snapshot. Exact instruction counts suggest the
configured limits were reached (Hypothesis); neither file records a stop reason.

Confirmed: capture-a starts at CPU `$8970`, physical bank 0, bank offset
`0x0970`, file `0x00980` (CSV line 2). capture starts at `$C4C5`, bank 14,
bank offset `0x04C5`, file `0x1C4D5` (line 2). Neither contains exec events at
`$FFF4`, `$FD8F` or `$C3D4`. These are runtime excerpts, not boot traces.
Absolute frame counters alone do not establish reset history.

Confirmed: the first full mapping snapshot appears at capture-a line 974,
instruction 768, mode=0 R6=12 R7=13; capture line 2006, instruction 1709,
mode=0 R6=0 R7=1. Unknown fields before those points are expected when attaching
to a running game. All 9229 / 98190 ROM-space exec snapshots with complete
tracker state agree with independent Mmc3.resolve and observed pc_prg_offset.
All ROM-space PCs resolve; 30 / 102 exec events have no PRG mapping and execute
in RAM (first examples `$07E1/$07E4`). These are not malformed ROM offsets.
RAM code bytes were not captured and are Unknown.

Confirmed: 149 / 1236 write rows attributed to ROM absolute STA/STX/STY
instructions match both operand address and source CPU register. This is a
focused callback consistency check, not validation of every CPU instruction
or interrupt/DMA bus cycle. Other store modes were not evaluated.

## NMI / IRQ observations

Confirmed: capture-a contains one `$FFF1 -> $FBBB` entry at frame 1156,
lines 9917–9918. capture contains 11 such entries, one on each frame
2518–2528. First pair: lines 1630–1631. Both PCs map to bank 15:
`$FFF1`: bank offset `0x1FF1`, file `0x20001`, ROM `4C BB FB`;
`$FBBB`: bank offset `0x1BBB`, file `0x1FBCB`, ROM `24 4F` (BIT $4F).
The observed vector route supports NMI entry; interrupt-event callbacks were
not logged separately.

Confirmed first-entry path in both files:
`$FBBB -> $FBBD -> $FBC3 -> $FBC5 -> $FBDF`.
Evidence: capture-a lines 9918–9922 / capture lines 1631–1635. All in bank 15,
file offset = CPU + `0x10010`; branch bytes at `$FBBD`: `30 04`, at `$FBC3`:
`70 03`, at `$FBC5`: `4C DF FB`. P becomes `$87` after BIT: N=1,V=0.
This establishes the first observed branch choices; it does not prove RAM
$4F has a constant value in other frames or modes.

Confirmed absence in these excerpts: no exec at IRQ route `$FFF7/$FCD9`
(bank 15, file `0x20007/0x1FCE9`). This does not show IRQ is unused in matches.

## Observed mapper writes

Confirmed totals: capture-a has 70 mapper writes (36 bank-select, 34 bank-data);
capture has 627 (319 select, 308 data). Only `$8000/$8001` addresses occur;
no `$A000/$A001/$C000/$C001/$E000/$E001` writes appear in these excerpts.
These are bus event counts, not distinct instruction-site counts.

Confirmed early sequence in capture-a:

| CSV line | Frame | CPU PC | Bank / bank offset / file | ROM bytes | Bus write |
| --- | --- | --- | --- | --- | --- |
| 958 | 1155 | `$EEDC` | 15 / `0x0EDC` / `0x1EEEC` | `8D 00 80` | `$8000 = 7` |
| 964 | 1155 | `$EEE6` | 15 / `0x0EE6` / `0x1EEF6` | `8D 01 80` | `$8001 = 13` |
| 969 | 1155 | `$EEEE` | 15 / `0x0EEE` / `0x1EEFE` | `8D 00 80` | `$8000 = 6` |
| 973 | 1155 | `$EEF5` | 15 / `0x0EF5` / `0x1EF05` | `8D 01 80` | `$8001 = 12` |

The following snapshot maps windows to banks `[12,13,14,15]`.
Capture lines 1990,1996,2001,2005 show the same helper selecting R7=1,
R6=0, followed by mapping `[0,1,14,15]`. These are observed runtime switches,
not RESET initialization values.

## Next capture

Keep these files. Start a new file paused at RESET vector entry `$FFF4`
before executing its JMP; ensure the Lua script is active there. Capture
`$FFF4 -> $FD8F` and startup with no input. Use 1000000 instructions initially:
the current script has been edited to 100000, while the earlier guide describes
1000000. Rename existing capture.csv before running because the script truncates
its output. Stop the script normally to flush/close the file.

Send `boot-a.csv` and a repeated `boot-b.csv`, plus metadata.txt with Mesen
version, ROM hash, power cycle vs warm reset, RAM initialization settings,
region, inputs and frame range. If the breakpoint is missed, report it rather
than renaming another runtime excerpt as boot. For IRQ, record a separate
documented gameplay/menu scenario over a longer range; absence is acceptable.
Do not compare these two existing files as identical repeated boots: they
start at different PCs and frames. No causal conclusion follows from row diff.
