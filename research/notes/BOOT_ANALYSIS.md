# Static boot and interrupt analysis

Later dynamic evidence is in DYNAMIC_BOOT_ANALYSIS.md and MMC3_RUNTIME.md.
Unknowns below describe the static-analysis stage, not a denial of later captures.

Analyzed 2026-11-07 from the local read-only ROM. SHA-256:
`39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.
The fixed final PRG bank is physical bank 15, CPU `$E000-$FFFF`, file offsets
`0x1E010-0x2000F`. Its mapping does not depend on MMC3 PRG mode, R6 or R7.

## Confirmed entry bytes

Offsets below are whole-file offsets. Bytes are from the local image; the
disassembly was produced by `research.tools.disassemble_6502`.

| CPU address | Physical bank / file offset | Bytes | Decoded instruction(s) | Status |
| --- | --- | --- | --- | --- |
| `$FD8F` | bank 15 / `0x1FD9F` | `78 D8 A9 08 8D 00 20` | `SEI; CLD; LDA #$08; STA $2000` | Confirmed |
| `$FBBB` | bank 15 / `0x1FBCB` | `24 4F 30 04 50 0A 70 1C 70 03` | `BIT $4F; BMI $FBC3; BVC $FBCB; BVS $FBDF; BVS $FBC8` | Confirmed |
| `$FBC5` | bank 15 / `0x1FBD5` | `4C DF FB` | `JMP $FBDF` | Confirmed |
| `$FBC8` | bank 15 / `0x1FBD8` | `4C 3D FC` | `JMP $FC3D` | Confirmed |
| `$FCD9` | bank 15 / `0x1FCE9` | `48 8A 48 98 48 8D 00 E0 8D 01 E0` | `PHA; TXA; PHA; TYA; PHA; STA $E000; STA $E001` | Confirmed |
| `$FFF1` | bank 15 / `0x20001` | `4C BB FB` | `JMP $FBBB` (NMI vector target) | Confirmed |
| `$FFF4` | bank 15 / `0x20004` | `4C 8F FD` | `JMP $FD8F` (RESET vector target) | Confirmed |
| `$FFF7` | bank 15 / `0x20007` | `4C D9 FC` | `JMP $FCD9` (IRQ/BRK vector target) | Confirmed |

The vector words at `$FFFA/$FFFC/$FFFE` are `$FFF1/$FFF4/$FFF7`. The target
stubs above are three-byte absolute JMPs. This establishes vector routing, not
which interrupt occurs first or whether an interrupt is enabled at runtime.

## Static control-flow method

Each handler was analyzed as an independent root: RESET `$FD8F`, NMI `$FBBB`,
IRQ `$FCD9`. The walker follows both target and fall-through for conditional
branches, follows absolute JMP/JSR destinations, and also considers a JSR
continuation as reachable after a possible return. It does not decide a branch
from unknown flags, return values, RAM or register contents. RTS/RTI/BRK/KIL
stop a path; indirect JMP targets are not guessed. Edges into `$8000-$DFFF`
are reported as external because their physical PRG bank requires a known MMC3
state. The resulting instruction set is a static candidate graph, not an
execution trace.

At NMI entry, bytes `30 04`, `50 0A`, `70 1C`, and `70 03` encode conditional
branches. Their outcomes depend on processor flags; neither branch order nor
the selected path is confirmed statically. Static RESET traversal reaches an
external edge at `$C3D4`; its bank and code are Unknown without a captured MMC3
state at that edge.

## MMC3 write candidates

These are reachable store instructions in at least one branch of the static
graphs rooted at RESET/NMI/IRQ. The instruction bytes and decoded operands are
confirmed from the ROM; actual execution and order remain Unknown until Mesen
traces exist. File offsets are in the full ROM.

| CPU PC | Bank 15 / file offset | Bytes | Static instruction | Status |
| --- | --- | --- | --- | --- |
| `$EEDC` | `0x1EEEC` | `8D 00 80` | `STA $8000` | Confirmed bytes; execution Unknown |
| `$EEE6` | `0x1EEF6` | `8D 01 80` | `STA $8001` | Confirmed bytes; execution Unknown |
| `$EEEE` | `0x1EEFE` | `8D 00 80` | `STA $8000` | Confirmed bytes; execution Unknown |
| `$EEF5` | `0x1EF05` | `8D 01 80` | `STA $8001` | Confirmed bytes; execution Unknown |
| `$FBF9` | `0x1FC09` | `8E 00 80` | `STX $8000` | Confirmed bytes; execution Unknown |
| `$FBFF` | `0x1FC0F` | `8D 01 80` | `STA $8001` | Confirmed bytes; execution Unknown |
| `$FC03` | `0x1FC13` | `8E 00 80` | `STX $8000` | Confirmed bytes; execution Unknown |
| `$FC09` | `0x1FC19` | `8D 01 80` | `STA $8001` | Confirmed bytes; execution Unknown |
| `$FC57` | `0x1FC67` | `8E 00 80` | `STX $8000` | Confirmed bytes; execution Unknown |
| `$FC5D` | `0x1FC6D` | `8D 01 80` | `STA $8001` | Confirmed bytes; execution Unknown |
| `$FC61` | `0x1FC71` | `8E 00 80` | `STX $8000` | Confirmed bytes; execution Unknown |
| `$FC67` | `0x1FC77` | `8D 01 80` | `STA $8001` | Confirmed bytes; execution Unknown |
| `$FC6C` | `0x1FC7C` | `8E 00 80` | `STX $8000` | Confirmed bytes; execution Unknown |
| `$FC72` | `0x1FC82` | `8D 01 80` | `STA $8001` | Confirmed bytes; execution Unknown |
| `$FCA6` | `0x1FCB6` | `8D 00 C0` | `STA $C000` | Confirmed bytes; execution Unknown |
| `$FCA9` | `0x1FCB9` | `8D 01 C0` | `STA $C001` | Confirmed bytes; execution Unknown |
| `$FCAC` | `0x1FCBC` | `8D 01 E0` | `STA $E001` | Confirmed bytes; execution Unknown |
| `$FCD0` | `0x1FCE0` | `8D 00 80` | `STA $8000` | Confirmed bytes; execution Unknown |
| `$FCDE` | `0x1FCEE` | `8D 00 E0` | `STA $E000` | Confirmed bytes; execution Unknown |
| `$FCE1` | `0x1FCF1` | `8D 01 E0` | `STA $E001` | Confirmed bytes; execution Unknown |
| `$FD0F` | `0x1FD1F` | `8D 00 E0` | `STA $E000` | Confirmed bytes; execution Unknown |
| `$FD3A` | `0x1FD4A` | `8E 00 80` | `STX $8000` | Confirmed bytes; execution Unknown |
| `$FD3D` | `0x1FD4D` | `8E 01 80` | `STX $8001` | Confirmed bytes; execution Unknown |
| `$FD41` | `0x1FD51` | `8E 00 80` | `STX $8000` | Confirmed bytes; execution Unknown |
| `$FD46` | `0x1FD56` | `8D 01 80` | `STA $8001` | Confirmed bytes; execution Unknown |
| `$FD4C` | `0x1FD5C` | `8D 00 E0` | `STA $E000` | Confirmed bytes; execution Unknown |
| `$FD7E` | `0x1FD8E` | `8E 00 80` | `STX $8000` | Confirmed bytes; execution Unknown |
| `$FD81` | `0x1FD91` | `8D 01 80` | `STA $8001` | Confirmed bytes; execution Unknown |
| `$FD85` | `0x1FD95` | `8E 00 80` | `STX $8000` | Confirmed bytes; execution Unknown |
| `$FD89` | `0x1FD99` | `8E 01 80` | `STX $8001` | Confirmed bytes; execution Unknown |
| `$FDE8` | `0x1FDF8` | `8D 00 A0` | `STA $A000` | Confirmed bytes; execution Unknown |

Indirect stores and indexed stores with a data-dependent effective address are
reported separately as unresolved candidates. Mapper register meaning follows
standard MMC3 address decode; actual values written and resulting bank state
are not inferred from these instruction bytes.

## RESET structure (static, not observed chronology)

Every row below is in physical bank 15. Bank-relative offset is `CPU - $E000`;
whole-file offset is `CPU + 0x10010`. Status Confirmed describes instruction
bytes and their local control-flow effect; execution, loop counts in practice
and timing remain Unknown until captured.

| CPU / file offset | Evidence bytes | Local interpretation | Status |
| --- | --- | --- | --- |
| `$FD98` / `0x1FDA8` | `A9 06 8D 01 20 85 4D` | Load 6; write `$2001` and `$4D` | Confirmed |
| `$FD9F` / `0x1FDAF` | `A2 FF 9A A2 08` | Load X=$FF, TXS, load X=8 | Confirmed |
| `$FDA4` / `0x1FDB4` | `2C 02 20 10 FB` | BIT `$2002`, BPL back to `$FDA4` | Confirmed |
| `$FDA9` / `0x1FDB9` | `2C 02 20 30 FB CA D0 F3` | BIT `$2002`, BMI self-loop; DEX/BNE to `$FDA4` | Confirmed |
| `$FDDA` / `0x1FDEA` | `20 64 EF A9 06 20 D3 EE` | Call `$EF64`; load 6; call `$EED3` | Confirmed |
| `$FDE2` / `0x1FDF2` | `A9 C0 85 4F A9 00 8D 00 A0` | Load/store `$4F`; direct mapper mirroring write site | Confirmed |
| `$FDED` / `0x1FDFD` | `AC 02 01` | Read `$0102`; RAM value not inferred | Confirmed bytes; value Unknown |
| `$FE0D` / `0x1FE1D` | `4C D4 C3` | Absolute JMP to switchable window `$C3D4` | Confirmed edge; physical target Unknown |

The wait-loop exit depends on reads, so the graph includes both outcomes and
does not claim the boot reaches the later rows. RAM `$0102`, `$0100,Y`, `$0215`
and `$0070,Y` influence the paths through `$FDED-$FE0B`; no initial values
are assigned. Calls are not emulated; continuations are possible-return edges.

## NMI and IRQ path observations (static)

- Confirmed, NMI `$FBBB` / bank 15 / file `0x1FBCB`: `24 4F` is BIT `$4F`.
  It takes N/V from bits 7/6 of that RAM byte. Subsequent BMI/BVC/BVS paths
  are data-dependent. RESET contains a store to the same byte, but that does
  not establish its value at a particular NMI. Runtime branch choice: Unknown.
- Confirmed, IRQ `$FCF1` / bank 15 / file `0x1FD01`: `A5 59 C9 01 F0 18`
  reads `$59`, compares 1 and branches to `$FD0F`. Further comparison against
  3 and reads from `$5C/$0559/$055B` select candidate paths. No IRQ source or
  game meaning is assigned to these RAM locations.
- Confirmed, shared helper `$EED7` / bank 15 / file `0x1EEE7`:
  `A9 07 8D 4E 00 8D 00 80` selects MMC3 register 7 and stores a software
  copy at `$004E` if this block executes. `$EEE9` selects register 6. The
  values written at `$EEE6/$EEF5` are calculated using stack reads and ASL;
  the walker does not evaluate that stack. Runtime bank numbers: Unknown.
- Confirmed, return region `$FCD0` / bank 15 / file `0x1FCE0`: `8D 00 80`
  is a bank-select write; `$FCD8` / `0x1FCE8`: `40` is RTI. This establishes
  a candidate restoration path, not proof that saved values are valid.

Independent-root graph totals: RESET 191 candidate instructions / 5 direct
mapper-write sites; NMI 631 / 18; IRQ 131 / 17. Sets overlap and must not be
summed as execution counts. Private reproducible listings were generated as
`research/traces/reset-static.json`, `nmi-static.json`, `irq-static.json`; these contain
ROM-derived instruction bytes and remain ignored, not distributable artifacts.
The CLI can regenerate the graph for each `--entry`. Indirect jumps and
nonfixed edges are explicit stops; no complete-bank linear sweep is claimed.

No gameplay hypotheses are introduced in this analysis. Hypothesis status is
reserved for later interpretations supported by captures but not yet verified.

## Dynamic unknowns

- Dynamic order and frequency of RESET, NMI and IRQ paths: Unknown.
- Values of A/X/Y/status/RAM at each branch and store: Unknown.
- Actual MMC3 register values and PRG bank transitions: Unknown.
- Mapping and code at static edges below `$E000`: Unknown until state is logged.
- IRQ source/timing, NMI cadence and RAM initialization: Unknown.

Collect the captures described in [MESEN_SETUP_WINDOWS.md](MESEN_SETUP_WINDOWS.md)
and preserve the [TRACE_FORMAT.md](TRACE_FORMAT.md) metadata before interpreting
execution behavior.
