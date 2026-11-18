# E2.3.1 - completed 2026-11-18

## Changes and evidence

Reviewed the unfinished six-file callback change in the existing task/E2.3.1
worktree, and applied the same API change against current committed base bbaac40
in a new isolated task/E2-completion worktree. The older worktree is untouched.
ClassicAnimationScript.EndHandler now receives RAM, object index and ROM explicitly.
All five callers cache a static delegate; no captured closure/delegate is created per call.
The animation interpreter operation order and end-handler bodies are unchanged.

Changed Core files: ClassicAnimationScript.cs, ClassicPlayerAnimation.cs,
ClassicScoreScreenMotion.cs, ClassicShot.cs, ClassicVictoryMotion.cs and ClassicHalfTimeMenu.cs.

## Release measurements

Same initial capture a5-field-a-232e7de4.csv at its first logic boundary,
seed 12345, pads 1/2, 8,711 steps x 32 batches = 278,752 measured Step calls.
Construction, input generation, load/save, hashes, assertions and output excluded.

| Revision | Bytes | Bytes/step | Steps/s |
| --- | ---: | ---: | ---: |
| bbaac40 baseline | 256,655,360 | 920.7301 | 89,941 |
| callback change, isolated measurement | 0 | 0.0000 | 80,055 |

Runtime .NET 8.0.34, Windows 10.0.19045, x64, 20 logical processors.
Timing varies; no speedup is claimed. Zero allocation is confirmed after warm-up.
The concurrent regression-suite sample also reported zero bytes (39,772 steps/s
under other tests' CPU load), and is not used for the isolated comparison.

## Validation

121 targeted tests passed: animation/player actions, shots, score screen,
victory, half-time, MesenMatchStepTests and prefix determinism/performance.
The additional isolated Release measurement passed (1 test).
The original ROM, snapshots, and previous unfinished results-screen/NMI work are untouched.
Logs remain private under artifacts/e2/ in the isolated worktree.

## Limits / handoff

No allocation site remains in the measured complete path; this alone does not
prove every possible mode or unsupported screen. E2.3.2 supplies strict
whole-match acceptance with additional seeds. Integrate the callback hunks only,
preserving the main checkout's unrelated results-screen/NMI changes.
