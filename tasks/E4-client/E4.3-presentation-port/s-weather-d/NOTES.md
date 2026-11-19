# E4.3.s — Weather particles IV

## Files changed

- `src/Game.Presentation/Port/ClassicWeatherD.cs`: native 07:DCB1 port for effects 5 and 6.
- `tests/Game.Presentation.Tests/Port/WeatherDTests.cs`: complete-call ROM comparison, lifecycle sequences and argument validation.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

- DCB1-DCBE accepts only ($0466 & $7F) equal to 5 or 6. Bit 7 requests initialisation; other selectors return without writes.
- DCC4-DD19 initialises twelve particles in descending index order from ROM tables DDDB (X), DDE7 (Y), DDF3 (velocity). Y subtracts camera byte $EE and is stored to both $010C+Y and $0118+Y; X goes to $0100+Y and velocity to $0124+Y. The selector loses bit 7, $013F becomes zero, and animation follows immediately. RNG $45/$46 is not read.
- Effect 5 starts DCD8 SBC with carry=1 from CMP #5 at DCCB. Subsequent iterations **preserve the preceding Y subtraction carry**, including across LDA/STA/DEY/BPL: borrow propagates between particles.
- Effect 6 DCF2-DD10 uses inverted table X minus 7, with SEC on each iteration; its resulting carry feeds that iteration's camera subtraction at DD00. It does not propagate the preceding particle's Y borrow.
- DD1C-DD20 skips movement when $5C bit 7 is set. Initialisation, OAM writes and the final completion check still run.
- DD23-DD8F increments byte $013F, stores phase ($013F & 3) in $0C, and stores (particle index & 3) in $0D. Groups >= phase move X by +2 for effect 5 (saturating at $FF), or -2 for effect 6 (saturating at zero). The equal group decrements velocity then subtracts that updated byte velocity from Y, with byte wrap. Every particle decrements its lifetime byte; negative results reset velocity to 5 and lifetime to $70.
- DD91-DDCC always writes all twelve sprites at $0200-$022F for an active effect, independent of $05E3/$03AC. It writes Y, X, attributes, then tile (DDFF+index), in that order. For indexes <9 with (lifetime & 7)==0, attributes add $40 with byte wrap; all other sprites mask existing attributes with $C1. Both paths OR with 1. Frozen calls still update these attributes.
- DDCE-DDD7 clears $0466 when $013F >= $38 after OAM output, including frozen calls with an already-high counter. Moving $FF wraps to zero before the check. No PPU/mapper writes occur.
- Every byte-valued RAM state terminates with bounded loops and valid fixed-bank reads. No unsupported/hanging inputs require exclusion or `NotSupportedException` tests.

## API clarification / Handoff

The card requests `DCB1(Span<byte> ram)`, but the routine reads four ROM tables (DDDB, DDE7, DDF3, DDFF). The port takes `ClassicPrgRom rom` as a second parameter, consistent with E4.3.e/f, so table bytes remain external. NMI integration must supply the ROM. No shared helper changes are required.

The coordinator can incorporate the borrow and OAM findings into PRESENTATION.md / RESEARCH_LOG.md. All weather leaves e/f/r/s are now implemented; their NMI integration remains the coordinator's scope. Suggested next independent Codex leaf: E4.3.h (sprite flicker, background bank and HUD buffer).

## Hypotheses / limitations

No invented formulas or excluded states. Tests establish complete-call RAM equivalence; NMI timing and final pixels require integration verification.

## Verification

- Filtered `WeatherDTests` Release: **2 passed, 0 failed, 0 skipped**.
- `DCB1MatchesRom`: **81,616 ROM calls**: 3,000 random cases, 3,000 sequences of initialisation plus twenty calls, and 256 sequences of initialisation plus sixty calls. Long moving sequences cross the $38 lifetime boundary; direction and frozen/moving state vary independently. Camera values cover the full byte domain. No RAM values are excluded.
- Every call compares all non-stack RAM through PortTestKit, asserts no UnknownRead, and asserts no PPU/mapper writes. Initialisation also asserts that all 48 particle bytes are seeded exactly once before $0466 is updated.
- Asserted **23 path categories** cover both effects, initialisation/animation/inactive selectors, seed borrow/no-borrow, frozen/moving state, group gating, both X saturation paths, Y gating, lifetime reset, attribute addition/masking, and effect completion/continuation.
- Whole `Game.Presentation.Tests` Release suite: **43 passed, 0 failed, 0 skipped**.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.

## Done when

- [x] ROM tests ran; count printed and recorded.
- [x] Every branch category covered; no unsupported/hanging inputs.
- [x] Whole touched project passes; task validator has no warnings.
- [x] Files, confirmed evidence, hypotheses, tests and handoff recorded.
- [x] ROM/traces and extracted assets remain private and uncommitted.
- [x] Status done and owner cleared.
