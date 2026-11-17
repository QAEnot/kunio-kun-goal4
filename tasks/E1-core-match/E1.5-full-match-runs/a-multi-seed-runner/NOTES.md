# E1.5.a ? Multi-seed autonomous match harness

## Files changed
- `tests/Game.Core.Tests/HeadlessMatchRunTests.cs`: all A5 starts, seeded input, screen logs and a complete frontier summary.
- `tests/Game.Core.Tests/MesenMatchStepTests.cs`: removed the old single-start full-match test.
- Task status and this report. No Core or private input changes.

## Configuration
`KUNIO_RUN_FULL=1` enables the test (otherwise skipped). `KUNIO_RUN_SEEDS` is a comma-separated list of uint seeds (default `12345,1,42`); `KUNIO_RUN_STEPS` is the positive per-run cap (default 40000); `KUNIO_RUN_PORTS` is a comma-separated subset of ports 1..4 (default `1,2`), or `none` for neutral pads. Directions and A/B choices change every six logic steps with the original harness LCG. No Start/Select.

Every private top-level `a5-*.csv` with a start sidecar is used. RAM is reconstructed to the first 07:C478 entry from the capture snapshot and bus writes; the snapshot itself can start inside another routine. No ROM bytes, trace data or input snapshots are committed.

## Confirmed findings / verification
Base revision: `1b1f930` (the main checkout subsequently received more handlers).
- Release build succeeds.
- Opt-in run: 26 A5 starts x 3 seeds = 78 autonomous runs, **0 reach results**. Diagnostic assertion fails as intended; the ordinary suite skips this acceptance test.
- All 26 starts reconstruct the same initial state in this input set. Seed 12345 completes 1539 steps before ball movement $0F, seed 1 completes 182 before ball $10, seed 42 completes 306 before player $27.
- Summary: `Routine $8C9D (X=C, A=00, movement $0F)` -> 26; `$8C9D/...$10` -> 26; `$802D (X=0, A=00, movement $27)` -> 26.
- `MesenMatchStepTests` replay regression is run separately, with full results recorded below.

## Limits and follow-ups
This is a diagnostic harness, not evidence that a full match works or that ROM fidelity extends past the recorded windows. Headless mode omits NMI/IRQ and presentation leaves as documented by Core. E1.2/E1.3 ports and E1.5.b acceptance remain required. Rerun after new movement handlers are integrated; the frontier will change. E2.3 must distinguish successful prefixes from complete matches.

Release regression: filter `HeadlessMatchRunTests|MesenMatchStepTests`: 4 passed, 1 intentional skip, 0 failed (94 seconds). Event windows and A5 hybrid/pads-only replay remain green.
