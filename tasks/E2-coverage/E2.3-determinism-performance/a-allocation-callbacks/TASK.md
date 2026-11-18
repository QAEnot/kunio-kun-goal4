---
id: E2.3.1
title: Remove captured animation callbacks from Step
status: done
estimate: 60m
depends: 
scope: src/Game.Core/ClassicAnimationScript.cs; src/Game.Core/ClassicPlayerAnimation.cs; src/Game.Core/ClassicScoreScreenMotion.cs; src/Game.Core/ClassicShot.cs; src/Game.Core/ClassicVictoryMotion.cs; src/Game.Core/ClassicHalfTimeMenu.cs; tasks/E2-coverage/E2.3-determinism-performance/a-allocation-callbacks/
owner:
needs: rom
---

# E2.3.1

Replace the captured animation end-handler lambdas identified in ../NOTES.md with an explicit argument API and cached static callbacks (C# version supported by Game.Core). Do not change ROM operation order or interpreter effects. Measure Release allocation before/after with KUNIO_RUN_PERF=1; the supported prefix should allocate zero bytes per ClassicMatch.Step after warm-up. Run ROM differential tests for animation/player actions, shot, score, victory and half-time plus MesenMatchStepTests. If any allocating site remains, report evidence and split further. No snapshot/ROM data in Git.
