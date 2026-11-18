# E2.3.2 - completed 2026-11-18

## Changes

Added tests/Game.Core.Tests/HeadlessFullMatchPerformanceTests.cs.
Acceptance is opt-in with KUNIO_RUN_FULL=1 and requires Release.
Default matrix: seeds 100..119, first three sorted A5 capture starts, pads 1/2,
40,000-step limit. KUNIO_RUN_SEEDS, KUNIO_RUN_PORTS and KUNIO_RUN_STEPS may override
these for diagnostics; reduced overrides are not the default acceptance matrix.

Each case must reach screen $58=3. Unported paths and step limits fail the test.
An independent generator/run matches every step hash; a fresh ClassicMatch loaded
from the midpoint snapshot matches every subsequent hash and the entire final RAM.
The test additionally compares final RAM and results after the measured run.

## Confirmed result

Base bbaac40 plus the E2.3.1 cached-callback change and this test:
60/60 complete cases (20 seeds x 3 captures), no frontier/limit accepted.
All independent-run and midpoint-save/load hashes match.
Capture files: a5-field-a-232e7de4.csv, a5-field-ab-96a4e097.csv,
and a5-field-b-47789332.csv (see the private log for exact sampled paths).
The three captures have ONE distinct initial RAM hash; these are not three
independent match configurations. This is determinism/throughput evidence,
not additional ROM-fidelity proof or all-mode coverage.

471,018 measured complete-match Step calls, 6.247 seconds, 75,400 steps/s
aggregate (per-case 48,921..86,198 steps/s; every case exceeds 1,200),
ZERO measured bytes after warm-up. Each path is warmed by a complete run.
Input creation, construction, load/save, hashing, assertions and output are
outside measurement. Snapshot/input/reference allocations are intentional and excluded.
Runtime .NET 8.0.34; Windows 10.0.19045; x64; 20 logical processors.
Acceptance test passed in 41.5 seconds; timing is machine/load dependent.

## Validation / reproduction

From the repository root with its SDK:

```powershell
$env:KUNIO_RUN_FULL = '1'
dotnet test tests/Game.Core.Tests -c Release --filter FullyQualifiedName~HeadlessFullMatchPerformanceTests --logger 'console;verbosity=detailed'
```

The prefix/replay regressions passed with E2.3.1. Private measurement logs:
artifacts/e2/full-match-acceptance.log and after.log in task/E2-completion.
No private ROM, trace or snapshot was added to Git.

## Handoff

Coordinator: mark parent E2.3 done, preserve its earlier prefix report as
historical evidence, regenerate TASKS.md, and integrate without overwriting
unrelated results-screen/NMI changes. Remaining E1/E3/E4 work is outside E2.

## Integrated-checkout verification

Rechecked after applying the verified E2 hunks to the main working checkout,
preserving unrelated results-screen/NMI edits. Full acceptance and the strict
prefix allocation test: 2 passed. All 60 cases again reached results and matched
independent/save-load hashes. 471,018 Step calls, 6.870 s, 68,557 steps/s,
zero allocated bytes (concurrent regression load; not a speedup claim).
Log: artifacts/e2/integrated-acceptance.log. Output binaries were isolated via
UseArtifactsOutput/ArtifactsPath because another process held the ordinary test DLLs.

## Final committed-head check

The parallel coordinator integration included E2 source/tasks in main commit
3e784b9 alongside its independent results-screen work. No unrelated changes
were reset or overwritten. Rebuilt and verified that committed head with
separate output directories: complete-match acceptance, strict prefix cost,
and the updated regular match/results-screen acceptance all passed (3 tests).
The complete matrix again passed 60/60; 471,018 measured steps, 5.832 s,
80,764 steps/s, zero Step allocations. See artifacts/e2/final-head-acceptance.log.
The timing difference from earlier samples is load variation, not a new code change.
