# Emulator trace format

The analysis tools consume UTF-8 CSV. Legacy manual files use one row per CPU instruction. For
instructions that write to CPU memory, fill `write_addr` and `write_value`
with the exact bus address and byte value; leave both empty otherwise.

```csv
frame,pc,a,x,y,sp,p,write_addr,write_value,prg_mode,r6,r7
0,0xFD8F,0x00,0x00,0x00,0xFD,0x24,,,,,
```

`frame` is a decimal frame counter (hex with `0x` is also accepted). All other
numeric fields accept decimal or `0x`-prefixed hexadecimal. CPU registers and
addresses are bytes/16-bit values as appropriate. `p` is the 6502 status byte.
`prg_mode`, `r6` and `r7` are the MMC3 mapping state immediately before the
instruction at `pc` executes; enter all three or leave all three blank. After
a bank-select/data write, subsequent rows should carry the resulting state.
Keep the original emulator trace alongside any normalized CSV.

Required columns, in any order:

| Column | Meaning |
| --- | --- |
| `frame` | Emulator frame number |
| `pc` | CPU program counter before instruction execution |
| `a`, `x`, `y` | CPU registers before instruction execution |
| `sp` | CPU stack pointer before instruction execution |
| `p` | CPU status register before instruction execution |
| `write_addr`, `write_value` | Optional exact CPU bus write address and value |
| `prg_mode`, `r6`, `r7` | Optional explicit MMC3 state before the instruction |

When a ROM is supplied to `summary`, the tool adds `pc_file_offset` to its
in-memory summary for ROM-space PCs. `$E000-$FFFF` resolves to fixed bank 15
without register state. `$8000-$DFFF` is unresolved unless all MMC3 fields are
present. A write address remains a CPU bus address; it is not itself a PRG file
offset.

Example commands from the repository root:

```powershell
python -m research.tools.trace_tools summary research/traces/reset.csv --rom "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"
python -m research.tools.trace_tools diff research/traces/reset-a.csv research/traces/reset-b.csv
```

`diff` compares rows in order and reports changed columns and length delta; it
does not realign traces or determine why they differ. Compare captures only
when ROM, emulator version, reset method, frame range and inputs are recorded
and compatible. The summary treats CPU writes in `$8000-$FFFF` as mapper-write
events and labels standard MMC3 register aliases using address decoding.

## Lua event capture extension

`research/mesen/capture.lua` writes an `exec` row before each instruction and separate
`write` rows for its observed bus writes, in callback order. Multiple writes
(including RMW writes, stack writes and DMA-related traffic exposed by Mesen)
must remain separate. `instruction_id` links writes to the last exec snapshot;
it is not an assertion that every bus write is a normal instruction store.
All CPU fields, `frame`, and mapping fields in these rows refer to the exec
snapshot. `write_frame` is the frame at the write callback. This matters if an
instruction crosses a frame boundary. Interrupt-entry stack writes can be
associated with the preceding instruction; retain that caveat in analysis.

`pc_prg_offset` is the PRG-relative address returned by Mesen at exec time.
It excludes the header/trainer: whole-file offset = PRG start + this value;
physical bank = value // 8192, bank offset = value % 8192. Empty means unmapped
or not PRG. Summary prefers this observed mapping, resolving switchable code
even when R6/R7 are unknown. Out-of-range or fixed-bank contradictions count
as unresolved. The tool does not infer initial mapper values from addresses.

`prg_mode/r6/r7` become populated only after the Lua tracker observes all three;
these are software tracking fields, not a readback of hardware registers.
No reset defaults are assumed. The tracker decodes register aliases with
`address & 0xE001`. New captures are required after savestate loads. Do not
concatenate sessions or silently discard event rows. `diff` compares these
extension fields as well; it does not align by instruction ID.

The Lua output is already accepted by `summary` and `diff`. Keep the full
capture rather than manually splitting NMI/IRQ and losing ordering/context.

Task 3 recorder changes: unique timestamped output filenames and .meta.txt
sidecars with instruction count, first/last frame and stop reason on normal
script stop. Optional `maxFrames` bounds a short experimental window; the
instruction cap remains a safety limit. Sidecars are supplemental plain text,
not additional CSV rows. Actual ROM hash/version, input and screen state must
still be supplied manually. The runtime reporter does not automatically trust
or ingest these sidecars. Earlier files have no stop-reason metadata.
