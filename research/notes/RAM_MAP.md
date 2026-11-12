# RAM evidence map and next experiment

Scope: supplied traces identified in TRACE_QUALITY.md. This is a partial map
of **observed writes** to internal CPU RAM, not a recovered game object model.
Every address/range below has explicit status and evidence. The original trace
observations alone did not identify coordinates or velocities. A subsequent
ROM-matched disassembly review recovered static integration evidence; see
[SOURCE_MECHANICS.md](SOURCE_MECHANICS.md) for array bases, arithmetic and
precise limits. The historical tables below retain their original scope.
A5 now provides full starting RAM and known input: P1=field slot 0,
P2=keeper slot 10, `$05E6=3` in the sampled opening cooperative state.
See [A5_CONTROLLED_CAPTURES.md](A5_CONTROLLED_CAPTURES.md). General ownership
across modes and complete-match update cadence remain open.

## Statistics (Confirmed observations)

| Trace | Internal RAM write events | Distinct written bytes |
| --- | ---: | ---: |
| capture-a.csv | 915 | 223 |
| boot.csv | 1419 | 149 |
| reset-473b203e4480.csv | 1059 | 993 |

Counts exclude I/O, mapper writes and cartridge memory. CPU addresses
$0000-$1FFF are normalized to internal RAM with address & $07FF. No RAM read
events exist; read frequency is **Unknown**, not zero. First observed writes
have unknown previous values. A change counts differences between consecutive
captured writes to the same byte, not differences from a known initial image.
RMW old-value writes are retained. Stats are not full RAM dumps.

## Address map

CSV lines include the header. Source file offsets refer to ROM instructions;
RAM addresses themselves have no physical ROM offset.

| RAM | Status and confirmed evidence | Interpretation / remaining uncertainty |
| --- | --- | --- |
| $000C-$000D | Confirmed: RESET lines 101711/101718 write $0D=7/$0C=0 at PCs $ED3B/$ED44, bank 15, file 0x1ED4B/0x1ED54. Executed $ED46 is `91 0C`, STA ($0C),Y; line 101840 writes RAM $07E2. | Confirmed use as an indirect-address pair in this clearing path. General ownership/other uses Unknown; not object coordinates. Read bus events were not recorded. |
| $004C | Confirmed: RESET lines 7/9 write equal $08 to $2000/$4C, PCs $FD93/$FD96, bank 15/file 0x1FDA3/0x1FDA6. First NMI writes $08 to both again, lines 99351/99353. | Confirmed software PPU-control copy use on these paths; gameplay meaning Unknown. Other bits/states require analysis. |
| $004D | Confirmed: RESET lines 12/14 write $06 to $2001/$4D at $FD9A/$FD9D, bank 15/file 0x1FDAA/0x1FDAD. | Hypothesis: PPU-mask shadow, supported by this paired assignment. Not evidence that all future writes preserve equality. |
| $004E | Confirmed: boot.csv has 93 writes, 81 observed changes across 11 sampled frames, values 6/7. First line 394 at $EED9, bank 15/file 0x1EEE9; helper then writes bank select at $EEDC. Other writers $EEEB and $FCCE. | Confirmed software bank-select save/restore use on observed paths. Not a player state byte. |
| $004F | Confirmed warm-reset sequence: line 90130 $00 from $ECAF (15/0x1ECBF); 99360 $80 from $FBDB (15/0x1FBEB); 99670 $C0 from $FDE4 (15/0x1FDF4). NMI entry $FBBB BIT $4F consumes flag bits in its instruction semantics. | Hypothesis: initialization/NMI dispatch flags. Exact flag lifecycle outside these paths Unknown. |
| $0051 | Confirmed boot.csv: 23 bus writes, 12 changes across frames 197–207. $FCC1 (bank 15/file 0x1FCD1, bytes E6 51) executes once per sampled frame. First RMW pair lines 648/649 writes 19 then 20. Frame 206 line 91368: $C47A (bank 14/file 0x1C48A) writes zero. | Hypothesis: frame-progress synchronization byte. CMP $51 wait loops are documented in DYNAMIC_BOOT_ANALYSIS.md. Not a monotonic global frame number, position or speed. |
| $0052 | Confirmed boot.csv line 91364, frame 206: $C4D5 (bank 14/file 0x1C4E5, `8D 52 00`) writes 29; only one captured write. | Unknown purpose. Hypothesis: related to synchronization, because adjacent byte and same interval alone suggest a search target, not proof of a structure. |
| $0100-$01FF | Confirmed: many captured writes lie in this range. Example boot.csv $01E2 has 189 writes/188 changes across 9 sampled frames; first line 388. | Stack-compatible region, not an object-array identification. Individual writes need CPU opcode/SP analysis before labeling stack vs other data; high frequency alone is not a coordinate signal. |
| $0704 | Confirmed boot.csv: 88 writes/87 changes, all 11 sampled frames, values {0,1,2,4,5,6,7,8}. First line 430: $81A6, bank 0/file 0x001B6, `8E 04 07`, writes X=8. Other writer $81BA, bank 0/file 0x001CA. | Hypothesis: loop/index scratch or saved X. Purpose Unknown; no controlled motion stimulus exists. |
| $07E2 | Confirmed capture-a: 15 writes/11 changes in 2 sampled frames; first line 35. Nearby exec PCs $07E1/$07E4 execute RAM with no PRG mapping. | Hypothesis: operand in RAM-resident code. RAM code bytes and fetch/read events are absent; do not label coordinates. |
| $05E3 | Confirmed capture-a: 18 writes/9 changes, values 56–64, first line 1246. boot.csv: one write of 64, line 91563, PC $8038, bank 8/file 0x10048. | Unknown role; screen state and input differ/are unrecorded. Numeric variation alone cannot identify motion. |

## Address grouping

Confirmed statistical groupings (not proven structures): boot.csv $0004-$000B
are adjacent written bytes with no observed value change; $000C has changes
in multiple sampled frames, while $000D's observed changes occur in one frame.
RESET $0057-$00F8 form an adjacent written span with
no observed change in each byte. These are profiles from exported `ram.groups`.
Do not infer allocation boundaries, object stride or player counts from them.

`ram.addresses` exports write count, change count, unchanged writes, values,
frames, writer PC/PRG offsets and first/last line for every observed address.
Rank non-stack multi-frame changes for experiments, but separate initialization
fills, scratch registers, PPU copies and mapper bookkeeping first. Comparison
between current files is exploratory only; no matched gameplay inputs exist.

## Short controlled movement experiment

Goal: validate the statically recovered object fields and distinguish runtime
slot ownership, caller behavior and update cadence. Prioritize the position,
velocity and gravity arrays in SOURCE_MECHANICS.md; broad address screening
below remains useful for fields outside that recovered set.
No additional startup trace is required now.

1. Enter a playable match. Record team, controlled player, controller mapping,
   possession, score/time, camera position, ROM hash, actual Mesen version,
   region and RAM initialization settings. Pause at a consistent frame boundary.
   Save state A before the experiment; a screenshot helps identify the scene.
2. In capture.lua set `maxFrames=8`, `maxInstructions=150000` (safety cap).
   Filenames are now automatically unique. Save/load state **before starting
   each script**, never during recording. Stop the prior script first. The
   new frame-window option and metadata output still require GUI validation.
3. Reload A and record 8 frames idle, then stop script normally. Reload A and
   record 8 frames holding only Right; repeat Left, Up, Down. Confirm which
   player responds. Use frame advance for exact input timing and record the
   first/last frames of the held button; do not press other actions.
4. Compare idle vs direction profiles from the same save. A horizontal-position
   candidate should differ for Right/Left and less for Up/Down; reverse stimulus
   must reverse the pattern consistently. Camera, animation, AI and UI can also
   change. Inspect writer PC and effective address before assigning a role.
   Repeat only shortlisted tests; 8-frame samples are screening, not proof.
5. Create state B with a stationary/free ball under documented conditions.
   Record 8 frames idle, then from B a short pass/kick in one direction using
   the actual configured button. For a controlled possession test use a separate
   state C and document possession. If the ball is stationary because gameplay
   is paused/frozen, do not treat the capture as a motion baseline.
6. For shortlisted addresses only, obtain RAM $0000-$07FF before/after snapshots
   with the Memory Viewer export feature, if available (2048 bytes, CPU RAM).
   Keep filenames and frame references. Set targeted write breakpoints at a few
   candidates; capture 2–4 frames with PC/value and input timing. Read statistics
   require a separate targeted read capture; existing CSV cannot supply them.

Send the small CSVs (label idle/right/left/up/down/ball-idle/ball-kick), their
generated .meta.txt sidecars, a short session metadata.txt and state/screenshot
references. Loading A/B/C is a controlled experimental initial state, not cold
boot evidence. AI differences must be checked against the idle repeat; do not
infer physics from a single capture. Frame-window boundaries can cut instructions
and first/last frames; compare common interior frames. A safety-cap stop must
be marked truncated, not a completed 8-frame experiment.

Use `runtime_report ... --compare ...` for compact profiles; preserve raw CSVs.
Static position/velocity arithmetic is now documented in SOURCE_MECHANICS.md.
Behavioral interpretation of other changing addresses remains **Unknown** until
controlled observations and targeted tests establish their role.
