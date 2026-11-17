---
id: E1
title: Core simulation of a complete match (headless)
depends:
---

# E1. Complete match in Game.Core

Goal: `ClassicMatch` runs a whole match — kickoff, play, goals, set pieces, half time, second half,
end of match — from a match state without Mesen and without any unported path, for arbitrary pad
input. Presentation-only leaves (drawing) may stay skipped by `ClassicHeadlessHost`.

State on 2026-11-17: all event windows recorded in Mesen replay byte-exact (275/275 steps); the
headless full-match run (`MesenMatchStepTests.HeadlessRunReachesTheResultsScreen`) reaches step
~1033 (two goals, a set piece) before it hits an unported player/ball movement handler.

Order: E1.1 (dispatch registry) first — it removes the shared edit points so that E1.2/E1.3 leaves
can run in parallel. E1.4–E1.7 are independent of E1.2/E1.3 and of each other. E1.5.a (the
full-match run) is the integration check that depends on everything else.

Read [CONTEXT.md](CONTEXT.md) before any E1 task.
