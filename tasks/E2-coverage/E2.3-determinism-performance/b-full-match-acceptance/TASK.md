---
id: E2.3.2
title: Full-match determinism and allocation acceptance
status: done
estimate: 60m
depends: E1.5.b, E2.3.1
scope: tests/Game.Core.Tests/HeadlessFullMatchPerformanceTests.cs; tasks/E2-coverage/E2.3-determinism-performance/b-full-match-acceptance/
owner:
needs: rom
---

# E2.3.2

After E1.5.b proves matches can reach results, reuse the E1.5.a inputs and E2.3 prefix-test structure to require complete seeded matches twice and through a mid-match SaveState/LoadState. Compare per-step hashes and final results; reaching a frontier or the step limit is a failure, never a completed run. Keep expensive acceptance opt-in with KUNIO_RUN_FULL=1. In Release measure complete supported matches after warm-up: >=1200 logic steps/s and zero Step allocations. Document measured hardware, revisions, seeds and initial captures; do not infer ROM fidelity from determinism. Run existing prefix and replay regressions. Once acceptance succeeds, update parent E2.3 status/report (coordinator handoff if outside write scope).
