# E2.3 ? Determinism and performance: supported prefixes only

## Status
**Blocked for full completion.** The test implementation and a supported-prefix measurement are available; a full seeded match is not executable yet. This task was implemented after E1.5.a in the same isolated `task/E1.5.a` worktree, in a separate commit. No Core edits were made.

## Files changed
`tests/Game.Core.Tests/HeadlessPerformanceTests.cs`, this task card/report and follow-up leaves.

## Confirmed findings
Revision under test: `7547def` (E1.5.a plus main revision `b7d15f4`, including Ball $0F).
Start: private `a5-field-a-232e7de4.csv`, reconstructed to its first 07:C478 entry by the E1.5.a helper; not the arbitrary capture snapshot. Inputs are the harness LCG, ports 1/2, hold six steps. No recorded leaf effects or NMI/IRQ adoption.

| Seed | Completed steps | Save/load split | First unported path |
| --- | ---: | ---: | --- |
| 12345 | 1610 | 805 | ball movement $10 at $8C9D |
| 1 | 182 | 91 | ball movement $10 at $8C9D |
| 42 | 306 | 153 | player movement $27 at $802D |

Two independent runs match every successful-step state hash, frontier message and results flag. A fresh match receives `LoadState(SaveState())` at the split and matches every remaining prefix hash. **None reaches results.** This establishes determinism of these prefixes, not complete matches, all modes, or ROM fidelity beyond existing replay coverage.

## Release measurement
Command: `KUNIO_RUN_PERF=1 dotnet test tests/Game.Core.Tests -c Release --filter FullyQualifiedName~HeadlessPerformanceTests --logger "console;verbosity=detailed"` (PowerShell: set the env variable separately). Default test runs prefix determinism and skips the benchmark. Debug builds also skip the benchmark.

After four warm-up passes, 32 repeats of the 1610-step supported prefix measure `ClassicMatch.Step` only. Construction, input generation, SaveState, LoadState, hashing, assertions and output are excluded from measured time/allocations. There are no thrown exceptions inside the measured prefix.
- 51,520 measured steps; 0.782 s; **65,908 steps/s**, **1,098.5 steps per 1/60 s** (budget >=20). A prior sample was 56,256 steps/s, illustrating timing variation.
- **50,552,832 bytes total = 981.2273 bytes/step**, stable across both samples. The zero-allocation target is **not met**. The reporting benchmark passes the throughput gate and prints this outstanding target; it does not claim allocation acceptance.
- Runtime .NET 8.0.34; Windows 10.0.19045; 20 logical processors. These are local measurements, not universal minimums or full-match performance.

## Allocating call sites / handoff
Code inspection identifies captured lambdas constructing closures and delegates before each `ClassicAnimationScript.Run`:
- `ClassicPlayerAnimation.Advance`, line 77: captures x and rom.
- `ClassicScoreScreenMotion.Animate`, line 263: captures x and rom.
- `ClassicShot.Animate`, line 219: captures x and rom.
- `ClassicVictoryMotion.Animate`, line 224: captures x and rom.
- `ClassicHalfTimeMenu.Figure`, line 286: captures x.

The aggregate allocation measurement is confirmed; exact per-site shares have **not** been profiled. Player animation runs throughout the measured prefix, score-screen/shot callbacks are also reachable; victory/half-time call sites are additional risks, not claimed to contribute to this sample. Replace captured callbacks with an explicit argument API and cached static handlers under follow-up E2.3.1; retain operation order and ROM differential coverage. SaveState intentionally allocates a 2 KiB snapshot and is outside Step measurements. E2.3.2 supplies complete-match acceptance after E1.5.b and callback cleanup.

## Tests
- Release `HeadlessPerformanceTests`, opt-in benchmark: **2 passed**, 0 skipped/failed. Every successful prefix hash and save/load tail matched.
- The first experimental benchmark intentionally asserted zero allocation and failed with the measured total above; this was changed to reporting plus a documented follow-up, as requested by the task's allocation-reporting requirement. No production behavior was weakened or changed.
- E1.5.a revision `1b1f930` regression: four MesenMatchStepTests passed, full-match diagnostic skipped. Its opt-in matrix reported 0/78 complete matches with a complete frontier summary; Ball $0F was then integrated before the measurements here.
- Task graph validation and ordinary targeted tests are run before commit.

## Unresolved
Full-match determinism/performance, states beyond the first missing handlers, different modes/options, NMI-dependent rain/lightning behavior, and exact allocation attribution. Recommended next work: E1.3.f / E1.2.d to move the frontier, E2.3.1 to remove captured animation callbacks, then E2.3.2.
