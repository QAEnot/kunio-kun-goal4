# E4.3.l — Compressed name-table decoder

## Files changed

- `src/Game.Presentation/Port/ClassicNameTableDecoder.cs`: E8E6, E9D2, E9F9 and the shared decoder entry E941.
- `tests/Game.Presentation.Tests/Port/NameTableDecoderTests.cs`: all-screen ROM comparisons, byte-helper comparisons, zero-count PRG stream and unsupported-input/argument tests.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

- EA18 points to EA1A; EA1A..EB41 contains **37 eight-byte screen records**. Every current record has $1F bit 6 set, selecting CHR decoding. The records use CHR bases $76/$7A/$7E, stream indexes 0..$24 and destination selectors from EA12. These are read from the ROM in tests, not embedded assets.
- E8E6-E924 saves sprite bank shadows $05B8..$05BB, assigns background banks base/base+2 and sprite banks base+4..base+7 with byte wrap, loads $2C/$2D from EB42+2*$20 and sets $2A=0. EE9A/EE7D mapper writes are emitted through ClassicBanks.
- E941 writes $A000=0 (vertical mirroring), then reads commands until $00. EC8F dispatch leaves the handler address from E955..E95C in scratch $0C/$0D; the port preserves those RAM outputs.
- Four handlers: $01..$3F repeats the following byte; $40..$7F copies literal bytes; $80..$BF emits two adjacent runs of the same following byte using low-six-bit count and a second count; $C0..$FF repeats a literal block, saving its start at $32/$33 and rewinding $2C/$2D before each repeat. Every byte-counter do-loop uses zero as **256 iterations**. Command $00 itself terminates and therefore cannot encode a zero-count kind-0 run.
- E9D2 initially reads CPU ($2C),Y with Y=0, then tests $2A. For CPU mode ($2A bit 7 set), that value becomes $1C. For CHR mode, the CPU value is discarded: $2002 resets the latch, source high is written to **$0415** and $2006, source low to $2006, then the stale $2007 buffer is discarded and the next read becomes $1C. The source pointer increments with low/high carry. The port omits only the side-effect-free discarded internal-RAM CPU read in CHR mode; no ROM-observable RAM or bus write is omitted.
- E9F9 resets the latch, writes destination high/low to $2006 and $1C to $2007, then increments $2E/$2F with byte carry. This happens on every output byte, even during repeated runs.
- E92D-E940 restores sprite bank shadows in reverse order and applies EE9A. Background shadows remain the decoder's source mappings; E828 restores its final background choices afterwards. Final $4E is 5.

## Entry APIs / Handoff

- `E8E6(ram, rom, bus)` is the CHR loader target. The caller provides $1F/$20 from its screen record and $2E/$2F destination.
- `E9D2(ram, rom, bus, sourceBank = 6)` supports CHR and CPU reads. The optional source bank describes the current $8000-$BFFF mapping for CPU mode.
- `E9F9(ram, bus)` needs no ROM or register arguments.
- `E941(ram, rom, bus, sourceBank = 6)` is also public so E4.3.u can reuse the same decoder after its E8BA PRG setup. It reads $2A/$2C/$2D/$2E/$2F and does not configure banks itself.
- None of these routines depends on incoming A/X/Y: the original overwrites every register before use. The caller supplies a PPU increment of 1 and, for standalone CHR byte reads, the intended CHR mappings. E8E6 establishes all six mappings itself.

## Test setup / supported inputs

- The all-screen test constructs the boundary immediately before E895's `JSR E8E6`: record bytes 0/1 populate $1F/$20 and record byte 2 selects destination from EA12. All other RAM, including saved sprite shadows, is random. PPUCTRL starts with increment 1, as the loader requires. Initial latch/read-buffer state may be cleared because every source/output resets the latch and every CHR read discards the stale buffer. The first tested call is E8E6 itself; no E828 sound/NMI/outer-loader effects are included.
- Byte-helper oracle tests use a documented ROM-free CPU-bus preamble: set MMC3 CHR registers R0..R5 to 0,2,4,5,6,7, then clear the preamble write log. The port receives identical mappings. E9D2 alternates CHR pattern reads and CPU reads from source bank 06; low-byte pointer wraps are covered. E9F9 covers destination wrapping independently.
- A synthetic PRG stream is placed in an in-memory copy of source bank 01, keeping fixed-bank code unchanged. It tests every zero counter independently and emits **1,280 bytes**; original ROM files and cached original arrays remain untouched.
- CHR sources outside $0000-$1FFF are rejected because the original's dummy CPU read then reaches I/O/unmodelled space. CPU pointers reaching stack/I/O/PRG RAM are rejected by ClassicCpuSpace. Revisited command addresses without a terminator are rejected instead of allowing an unbounded decoder; self-modifying RAM streams are outside this contract. A synthetic CHR image consisting solely of count-one runs proves an unterminated stream is rejected on leaving pattern memory.

## Branch coverage / verification

- All-screen coverage observes actual original CPU next-PC outcomes for **19 CHR outcomes**: both outcomes of nine decoder/count/pointer branches and the CHR-only outcome of E9D8. The byte-helper test asserts both outcomes of E9D8/E9F4/EA0D. Combined, **all 20 outcomes of all ten original conditional branches** are covered, including all four command handlers. No original branch outcome is excluded.
- Filtered `NameTableDecoderTests` Release: **8 passed, 0 failed, 0 skipped**.
- E8E6: **222 complete SubroutineRunner calls** (six per screen, all 37 screens), banks 12/13, PPU model enabled. Another 37 independent oracle executions observe coverage.
- E9D2 and E9F9: **2,048 complete original CPU calls each**, with identical seeded mapper state.
- E941 synthetic PRG stream: **1 complete original CPU call**. Total differential calls: **4,319**.
- Every differential call compares all non-stack RAM through PortTestKit, requires UnknownRead=false and compares every ordered PPU/mapper write. Unterminated/unsupported-input tests assert `NotSupportedException` separately.
- Whole `Game.Presentation.Tests` Release: **95 passed, 0 failed, 0 skipped**.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.

## Hypotheses / follow-up

No invented compression rules or embedded ROM tables. Full E828 integration, post-decoder mirroring/background restoration and visual output remain E4.3.u/E4.3.n work. Shared helpers, Core and other task files were not changed. The coordinator may fold these findings into PRESENTATION.md / RESEARCH_LOG.md.

Suggested next Codex leaf: E4.3.u (screen loader driver), now unblocked by this decoder.

## Done when

- [x] ROM tests ran and printed counts; every table-listed screen compared.
- [x] All original branch outcomes asserted from CPU execution.
- [x] Unsupported/unterminated inputs throw with dedicated tests.
- [x] Whole touched test project and task validation pass.
- [x] Files, evidence, entry contracts, test setup and handoff recorded; private assets uncommitted.
- [x] Status done and owner cleared.
