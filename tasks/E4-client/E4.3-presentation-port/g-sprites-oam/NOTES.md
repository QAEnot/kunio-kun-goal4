# E4.3.g — Objects to OAM

## Files changed

- `src/Game.Presentation/Port/ClassicSpriteOam.cs`: native `Run(Span<byte> ram, ClassicPrgRom rom)` for 04:8031.
- `tests/Game.Presentation.Tests/Port/SpriteOamTests.cs`: random differential comparisons, real capture RAM comparisons, actual ROM branch observation and unsupported-pointer/argument tests.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

- The read-only `asm.py reach 04 8031` reports **323 instructions**, no calls. 8031-8035 returns without writes when $5C bit 7 is set.
- 8036-8064 starts with $05E3=$40 and OAM X=$FC, consumes the priority list backwards by decrementing $F4, and copies object coordinates to scratch $1C/$1D/$1E. Object index is entry & $1F. Scratch writes throughout the routine are preserved, even when a sprite is clipped later.
- 8066-8088 dispatches entry flags: exactly $20 in the upper bits selects one shadow sprite at 8216; exactly $40 selects two at 8240. Other flagged values set priority $20 and follow ordinary animation.
- 8089-80B0 derives the vertical clipping threshold from $1E-$1D, subtracting 6 after a byte borrow (otherwise $FF), and stores animation/direction, priority/flip, object palette and face selection in $20/$21/$24/$22.
- 80B2-8104: type $61+id=3 uses the special single-sprite path at 8296. Other types read the type table at 83D8, frame pointer and nine-byte frame record (count and four stream pointers). Type-table/frame boundaries used by the tests:

| Type | Frame table | Entries |
|---|---|---|
| 0 | 83EC..8491 | 83 |
| 1 | 84E0..856B | 70 |
| 2 | 856C..856F | 2 |
| 3 | special tile table 83CE..83D2 | 5 |
| 4 | 8492..84DF | 39 |
| 5 | 857A..85B5 | 30 |
| 6 | 85B6..85E3 | 23 |
| 7 | 85E4..866D | 69 |
| 8 | ACCF..ACDC | 7 |
| 9 | 866E..8675 | 4 |

- Face substitution 8125-8135 uses six-byte records from 82C6 up to 83BB (41 records); ASL/ADC carry is retained literally. Direction selects the raw X offset or its inverted value minus 7. Horizontal clipping uses the original sign branches, including partial OAM writes before rejection (8146-8170). Tile/palette attributes combine frame data, flip/priority and object palette.
- 8172-817D counts emitted sprites, advancing backwards four OAM bytes at a time. All 64 slots can be consumed; the main pass stops when X wraps to $FC. Shadow paths preserve their differing sprite-count and clipping semantics.
- 818B-81B1 hides unused OAM Y values with $F8. Without weather, it clears down to slot zero. With any nonzero $0466, it reserves the first twelve slots, stopping when X falls below $30 (with the original at-least-once loop semantics).
- 81B4-8213 handles entries left when OAM filled: certain remaining objects with entry >=$0E and screen Y >=$C0 receive marker sprites using table 83D3, starting from OAM $FC and moving down. It then normalises $F4 to zero. Paused entry is the exception: the count is untouched.
- The routine writes RAM only: no PPU, DMA or mapper writes. All animation reads use CPU space mapped with source bank 04 through the existing ClassicCpuSpace helper. Production code is a native port; it contains no CPU interpreter.

## Branch evidence

The test independently executes the original with NesBus/Cpu6502 to observe the actual next PC at every conditional branch. It asserts **64 outcomes across all 33 conditional branches**: 31 branches both ways, and two provably one-way branches:

- 8164 BMI follows the failed BPL at 8162 on unchanged LDA flags; its fall-through is impossible.
- 8276 BCC repeats the already-passed comparison at 8247 on the same $1E/$56 values, with no writes to either between them; its fall-through at 8278 is impossible.

Coverage includes OAM exhaustion from both ordinary emission and the first wide-shadow sprite, all horizontal sign cases, both clipping thresholds, weather clearing, paused/empty lists, and both remaining-marker paths. These claims come from observed ROM branches, not branch categories inferred from the port.

## Supported / unsupported states

- Random test lists have 0..20 entries, object IDs 0..18, flags 0/$20/$40/$80, all ten types, valid frame ranges above, both direction bits and faces 0..40. Coordinates, OAM contents and other RAM are random. Paused/unpaused and weather/nonweather paths are systematically included.
- All **32** available `research/traces/*.csv.start.txt` RAM images are also compared unmodified via CaptureStart.Load, regardless of their capture entry PC; each is used as the input to the complete 8031 call with banks 8/9.
- Indirect pointers reaching CPU stack ($01C0-$01FF and mirrors), I/O or PRG RAM throw `NotSupportedException` via ClassicCpuSpace. Dedicated synthetic-PRG tests exercise $01C0, $2000 and $6000 without copying or modifying private ROM bytes. These inputs are unsupported rather than given invented data. No hanging input was found in the supported table/list ranges.

## Verification

- Filtered SpriteOamTests Release: **6 passed, 0 failed, 0 skipped**.
- `MatchesRom`: **6,000 complete ROM calls** compared by SubroutineRunner (banks 8/9), plus 6,000 independent coverage executions on the same inputs. Every differential call compares all non-stack RAM through PortTestKit, asserts UnknownRead=false and no PPU/mapper writes.
- `CaptureStartsMatchRom`: **32 complete ROM calls** on private capture RAM, all match, no skips. Total differential calls: **6,032**.
- Entire `Game.Presentation.Tests` Release suite: **54 passed, 0 failed, 0 skipped**.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.

## Hypotheses / Handoff

No guessed graphics constants or embedded tables. Final image/timing equivalence remains NMI/renderer integration work; complete-call RAM equivalence is established here. The coordinator's presentation host should invoke this port at far $01 after separately applying the wrapper's RAM effects; no shared helper/Core changes are needed. Findings can be folded into PRESENTATION.md / RESEARCH_LOG.md by the coordinator.

Suggested next independent Codex leaf: E4.3.i (graphics streaming into the queues).

## Done when

- [x] Random and capture ROM comparisons ran; counts printed and recorded.
- [x] All reachable branch outcomes asserted; impossible outcomes explained.
- [x] Unsupported indirect reads throw and have dedicated tests.
- [x] Whole test project and task validation pass.
- [x] Files, evidence, limitations, tests and handoff recorded; private inputs remain uncommitted.
- [x] Status done and owner cleared.
