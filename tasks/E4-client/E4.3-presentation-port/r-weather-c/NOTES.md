# E4.3.r — Weather particles III

## Files changed

- `src/Game.Presentation/Port/ClassicWeatherC.cs`: native `DA81(Span<byte> ram)` port.
- `tests/Game.Presentation.Tests/Port/WeatherCTests.cs`: complete-call ROM comparisons and invalid RAM validation.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

- DA81-DA8C dispatches $0466=$84 (initialise), $04 (animate), or returns without writes for every other selector.
- DA8F-DACE seeds twelve particles using RNG $45/$46 read-only, with scratch $0C/$0D. The starting index is $45 & 7, decremented with wrap to 11. The first pass visits Y=11,9,7,5,3,1; the second visits Y=10,8,6,4,2,0. Each index receives X, phase and Y in $0100-$0123. Generator ADC at DAB6 has carry zero from the fourth ASL of Y (all Y values are <=11). $0466 becomes 4 and animation follows immediately.
- DAD1-DAD9 copies wind $0140/$0141 into scratch $0C/$0D. DADD-DAEF adds horizontal wind and $80 to X, with separate carry clears, and vertical wind to Y. DAF2-DB0A repeats both wind additions when the particle phase has bit 6 set.
- DB0D-DB28 compares updated byte Y with $B2. On Y >= $B2, nonnegative vertical wind wraps Y to phase & 7; negative wind wraps to (phase & 3) | $B0. The CMP carry survives both paths, so the phase ADC at DB2E advances by **2 on wrap**, and by **1 otherwise**, with byte overflow.
- DB36-DB77 emits OAM only when $05E3 is nonzero. It writes min($05E3,12) sprites at $0200-$022F; $03AC selects particle Y versus hidden $F9. Tile is 7, attributes are (updated phase & $C0) | 1, and sprite X is the updated particle X. The routine updates all twelve particles even with OAM disabled.
- This routine reads no ROM tables and makes no PPU/mapper writes. It needs only RAM, matching the requested API.
- All byte-valued RAM states terminate; initialisation visits twelve particles and animation/OAM loops are bounded. No hanging or unsupported inputs need exclusion or a `NotSupportedException` test.

## Verification

- Filtered `WeatherCTests` Release: **2 passed, 0 failed, 0 skipped**.
- `DA81MatchesRom`: **66,000 ROM calls** (3,000 random complete calls plus 3,000 independent sequences of initialisation and twenty animation calls). RAM has no excluded states. Selector, RNG start index, sprite count and visibility limits are systematically cycled; other RAM bytes are random.
- Every call asserts no unknown reads, compares all non-stack RAM via PortTestKit, and asserts no PPU/mapper writes.
- **23 branch categories** asserted, plus all eight initial index values. Initialisation write checks prove each of the 36 particle bytes is seeded exactly once before $0466 changes, and verify the odd/even Y-pass sequence. Animation coverage includes wind doubling, both wrap directions, carry/no-carry phase advance, OAM disable/enable, visibility equality/greater/visible branches, and sprite-count/twelve/both termination limits.
- Whole `Game.Presentation.Tests` Release project: **41 passed, 0 failed, 0 skipped**.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.

## Hypotheses / limitations

No guessed formulas or excluded states. Complete-call RAM equivalence does not establish NMI timing or final raster output; those remain integration work.

## Handoff

No helper/API changes required. The coordinator can incorporate the OAM and phase-carry findings into PRESENTATION.md / RESEARCH_LOG.md. Suggested next leaf: E4.3.s (07:DCB1), the remaining weather effect.

## Done when

- [x] ROM tests ran, count printed and recorded.
- [x] Branch categories and all eight start indexes asserted; no unsupported states.
- [x] Whole touched test project passes; task validation has no warnings.
- [x] Files, evidence, hypotheses, tests and follow-up recorded.
- [x] ROM/traces and extracted assets remain private and uncommitted.
- [x] Status done and owner cleared.
