# E4.3.f вЂ” Weather particles II

## Files changed

- `src/Game.Presentation/Port/ClassicWeatherB.cs`: native 07:DB78 port.
- `tests/Game.Presentation.Tests/Port/WeatherBTests.cs`: complete-call differential test and argument validation.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

- DB78-DB83 accepts $0466=$83 for initialisation or $03 for animation; every other selector returns unchanged.
- DB84-DBB7 sets $013D/$013E to $80, copies RNG $45/$46 into scratch $0C/$0D, then seeds twelve particles in descending index order. XOR/ADC preserves carry from one iteration to the next; the initial carry is **1 from CMP #$83 at DB7B**. RNG bytes themselves are not changed. $0124-$012F is cleared, $0118-$0123 comes from ROM $DCA5-$DCB0, $0100-$010B comes from the scratch generator. $0466 becomes 3, then execution falls through to animation/OAM.
- DBBA-DBBE skips particle movement when $5C bit 7 is set, but still writes OAM DC64-DCA4. Initialisation is not skipped by that bit.
- DBC3-DBE1 increments each byte age before comparing with $6E; $FF wraps to zero without a respawn. Respawn clears age and horizontal velocity, and puts X at $013D + (($45 & $1E) - $0F), with byte wrap.
- DBE4-DBF6 computes Y as $013E minus age, hiding with $F9 on borrow or a result >=$C0. DBF9-DC1C sets scratch damping terms for ages <20, 20..39 and >=40.
- DC1E-DC24 uses the **negative flag of byte CMP**, not a mathematical signed/unsigned less-than comparison. DC26-DC5B increments/decrements byte velocity and conditionally adjusts X before adding velocity. All operations retain original wrap and order.
- DC64-DCA4 always writes twelve sprites at $0200-$022F for an active effect, regardless of $05E3. Visibility uses $03AC and $56; tile is 7, attributes are 1 or $41 depending on velocity sign. No PPU or mapper writes occur.
- Every byte-valued RAM state terminates with bounded loops and valid reads. No hanging/unsupported state or corresponding `NotSupportedException` exclusion exists.

## API clarification / Handoff

The card requests `DB78(Span<byte> ram)`, but DBA7 reads ROM table DCA5+X. The implemented entry takes `ClassicPrgRom rom` as a second parameter, following the table-reading API established by E4.3.e. This keeps ROM bytes external instead of embedding an extracted table in source. The caller integrating the NMI must pass the ROM. No shared helpers or files were changed.

The coordinator can fold these findings into PRESENTATION.md / RESEARCH_LOG.md. Suggested next independent weather leaf: E4.3.r (07:DA81).

## Hypotheses / limitations

No guessed constants or unverified mechanics. Complete-call RAM equivalence does not establish NMI timing or final pixels; those belong to integration tasks.

## Verification

- Filtered `WeatherBTests` Release run: **2 passed, 0 failed, 0 skipped**.
- `DB78MatchesRom`: **66,000 ROM calls**, comprising 3,000 random-state calls and 3,000 sequences of initialisation plus twenty animation calls. RAM is unrestricted (selected bytes are additionally cycled across their full domain); all non-stack RAM is compared by PortTestKit. UnknownRead is asserted false; PPU/mapper writes are asserted empty.
- Asserted set of **27 path categories** covers dispatch, generator carry, freeze, respawn, borrow/high/visible height, all three age ranges, CMP negative flag and both signs of each updated velocity, sprite visibility limits/clipping, and both attributes. All loops execute their taken and terminal branches.
- Whole `Game.Presentation.Tests` Release project: **39 passed, 0 failed, 0 skipped**.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.
- Initial sandbox restore failed NU1900 because the NuGet audit endpoint was inaccessible. Retrying the exact test command with network access restored packages and passed; no package or build settings were changed.

## Done when

- [x] ROM comparisons ran, count printed and recorded.
- [x] All branch categories asserted; no unsupported/hanging states excluded.
- [x] Whole test project passes and task validation is clean.
- [x] Files, evidence, hypotheses, results and integration handoff recorded.
- [x] Private ROM/trace data remains uncommitted.
- [x] Task done and owner cleared.
