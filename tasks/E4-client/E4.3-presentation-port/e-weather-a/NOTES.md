# E4.3.e — Weather particles I

## Files changed

- `src/Game.Presentation/Port/ClassicWeatherA.cs`: literal native ports of 07:D993 and 07:D891.
- `tests/Game.Presentation.Tests/Port/WeatherATests.cs`: complete-call ROM comparisons and invalid RAM validation.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

- 07:D993 dispatches effect $81 (initialise and return) / $01 (animate); other selectors return unchanged. Initialisation reads ROM tables DA46, DA5E, DA6A and RAM $013D, writes all twelve sprites at $0200-$022F, particle coordinates $0100-$0117, scratch $0C (ends at 12), and $0466 (becomes 1).
- Animation D9D8-DA45 advances $03AE **once per particle**, wrapping after 10; advances particle Y by $40 with byte wrap before comparison/subtraction of $BD. Each particle X uses the previous particle's current X (particle zero uses particle 11), DA52 and DA76. OAM Y is hidden with $F8 when Y >= $013E; attributes become zero (initialisation writes 1).
- 07:D891 dispatches $82 (initialise then animate) / $02 (animate). Initialisation D89D-D8C2 uses **ROM instruction bytes** D899+Y and D8A1+Y as seed tables, including the carry from `LSR Y` in `ROL`. Respawn D922-D936 increments $05E4 and reads instruction bytes D891+X as another table. These are deliberate reads in the original, not RNG calls.
- D8C5-D8F0 selects tile/attributes through signed wind $0140: small magnitudes (-2..2), positive >=3, negative <=-3. It writes scratch $0C/$0D on every active call.
- D8F4-D94A updates twelve particles even when $05E3 is zero. Nonzero $05E3 enables OAM output D951-D98F, limited to twelve sprites; $03AC selects visible sprite Y versus $F9. The final life byte selects falling/landing tiles.
- **Both routines write OAM**, directly at $0200-$022F. They make no PPU or mapper writes and do not read RNG $45/$46. This refines the static generalisation in PRESENTATION.md.
- All byte-valued input states terminate: loops have fixed twelve-particle bounds, and all ROM indexes remain in the fixed bank. No hanging/unsupported input needs a `NotSupportedException` exclusion or test.

## Verification

- Filtered WeatherATests: 3 passed, 0 skipped. Each entry executed **6,360 ROM calls**: 3,000 unrestricted random RAM cases (systematically cycling selector, wind and OAM limits), plus 160 independent sequences of one initialisation and 20 animation calls. All non-stack RAM is compared with PortTestKit; UnknownRead is asserted false and PPU/mapper write lists empty.
- Asserted branch-category sets: D993 9 categories, D891 19 categories, including inactive/init/animation, phase and height wrap, visibility, all wind classes, lifecycle, seed clamp, OAM gating and termination.
- Entire Game.Presentation.Tests Release suite: **37 passed, 0 failed, 0 skipped**.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.

## Hypotheses and limitations

No unverified formulas or excluded RAM states. Tests establish complete-call state equivalence, not cycle timing or final raster output; NMI integration is a separate task.

## Handoff

The coordinator should fold the confirmed OAM and seed-source findings into PRESENTATION.md / RESEARCH_LOG.md. No shared helper changes are required. Suggested next leaf: E4.3.f (07:DB78).

## Done when

- [x] ROM tests ran, counts printed and recorded.
- [x] Branch categories asserted; no unsupported or hanging byte states.
- [x] Whole touched test project passes; task validation has no warnings.
- [x] Findings, files, hypotheses, validation and handoff recorded.
- [x] ROM, traces and extracted assets remain private and uncommitted.
- [x] Task status done, owner cleared.
