# Observed warm RESET and recurring execution

Source: reset-473b203e4480.csv, hash and limits in TRACE_QUALITY.md. User
confirmed Reset, not Power Cycle. This is a partial warm-reset execution,
not a complete cold boot. Below, all source PCs are bank 15 unless indicated;
bank offset = PC - $E000; file offset = PC + 0x10010. Status: Confirmed from
events, with meanings restricted to decoded instructions and observed flow.

## Observed sequence

| CSV line / instruction ID | Frame | CPU PC / file offset | Evidence / effect |
| --- | --- | --- | --- |
| 2 / 1 | 1 | $FFF4 / 0x20004 | JMP $FD8F; next exec line 3 |
| 3 / 2 | 1 | $FD8F / 0x1FD9F | SEI; CLD follows |
| 7,9 (write rows) | 1 | $FD93,$FD96 / 0x1FDA3,0x1FDA6 | $2000=$08, $4C=$08 |
| 12,14 (write rows) | 1 | $FD9A,$FD9D / 0x1FDAA,0x1FDAD | $2001=$06, $4D=$06 |
| 18 / 13 through 75912 / 75907 | 1–10 | $FDA4 / 0x1FDB4 | BIT $2002 reached 37934 times; loop includes BPL $FDA4 |
| 75918 / 75913 | 10 | $FDB1 / 0x1FDC1 | STX $EC with X=0 after the observed loop exit |
| 76053 / 76007; 76056 / 76008 | 10 | $FDDA,$EF64 / 0x1FDEA,0x1EF74 | JSR $EF64 followed by target execution |
| 76099 / 76036 | 10 | $ED13 / 0x1ED23 | STA $2007; 3072 executions here, not RAM writes |
| 90130 (write) | 11 | $ECAF / 0x1ECBF | $4F=$00 |
| 90140 / 86647 through 99340 / 95847 | 11–12 | $ECBF / 0x1ECCF | BNE $ECBF self-loop, 9201 executions |
| 99344 / 95848; 99345 / 95849 | 12 | $FFF1,$FBBB / 0x20001,0x1FBCB | NMI vector route during initialization wait |
| 99630 / 95871 | 12 | $FDDD / 0x1FDED | Continuation after JSR $EF64, LDA #$06 |
| 99645–99673 (writes) | 12 | $EEDC…$FDE8 | Mapper assignments detailed in MMC3_RUNTIME.md |
| 99675 / 95903 | 12 | $FDED / 0x1FDFD | LDY $0102; subsequent branches recorded, previous RAM contents not inferred |
| 100819 / 97045 -> 100820 / 97046 | 12 | $FE0D -> $C3D4 | Destination bank 14, file 0x1C3E4 |

The trace ends at instruction 100000, PC $ED48, frame 12; completion of
initialization and entry into a match are Unknown. Counts describe these PCs,
not elapsed CPU cycles. Executed read operands are known from ROM disassembly;
the actual bus read values/counts were not logged.

## Initialization NMI path (Confirmed)

Lines 99345–99362 follow
`$FBBB,$FBBD,$FBBF,$FBCB,$FBCD,$FBCF,$FBD1,$FBD4,$FBD7,$FBD8,$FBD9,$FBDA,$FBDB,$FBDD,$FBDE`.
At $FBBB (`24 4F`) the subsequent flags select BMI-not-taken and BVC-taken.
$FBCF writes $4C=$08 (line 99351); $FBD1 writes $2000=$08 (99353).
$FBD7 is PLP; the following PLA instructions consume stack bytes; $FBDB
writes $4F=$80 (99360); $FBDE is RTS (`60`), followed by $EF70 (99363).
This particular initialization path does **not** exit through $FCD8 RTI.
The stack unwind and actual continuation are confirmed; generalizing this
behavior to every NMI would be incorrect.

## Recurring runtime execution (Confirmed within boot.csv)

boot.csv is a runtime excerpt, frames 197–207; its name does not prove boot
or match state. It has 11 $FFF1->$FBBB entries (first lines 36–37, last
101073–101074). Each sampled frame reaches $FCC1 INC $51, then $FCD8 RTI:
first lines 647 and 704; last 101684 and 101741. Addresses are bank 15,
file 0x1FCD1 and 0x1FCE8 respectively. Thus this NMI path differs from the
initialization NMI. No IRQ-vector/handler entry is observed in any current file.

| CPU pair | Physical bank / file offsets | Evidence in boot.csv | Interpretation |
| --- | --- | --- | --- |
| $AE41,$AE43 | 5 / 0x0AE51,0x0AE53 | first lines 716–717; 43137/43136 executions across 11 sampled frames | CMP $51 (`C5 51`), BEQ back (`F0 FC`): observed wait loop |
| $C4C5,$C4C7 | 14 / 0x1C4D5,0x1C4D7 | first 81588–81589; 4549 each, frames 205–206 | same compare/branch pattern; exact frame membership in JSON |

Hypothesis: $51 is a frame-progress synchronization byte; NMI increments it
and these loops wait on it. This is not a movement timer formula. Its write
at $C47A in frame 206 resets it to zero (see RAM_MAP.md), so it is not a
globally monotonic frame counter.

Observed JSR targets called in **each sampled frame**, with first call-site
line and total calls: $EE5A (bank 15/file 0x1EE6A; line 61; 11), $EFAD
(15/0x1EFBD; 327; 11), $C308 (14/0x1C318; 375; 11), $8003
(0/0x00013; 419; 11), $8614 (0/0x00624; 437; 88), $81F0
(0/0x00200; 431; 55). These are confirmed repeated procedures, not identified
player/ball updates. Names/roles remain Unknown. Call edges and target PRG
offsets are exported in JSON; interrupted-call recognition is conservative.
