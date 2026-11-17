---
id: E1.5.a
title: Multi-seed headless run harness
status: todo
estimate: 45m
depends: 
scope: tests/Game.Core.Tests/HeadlessMatchRunTests.cs; tests/Game.Core.Tests/MesenMatchStepTests.cs; tasks/E1-core-match/E1.5-full-match-runs/a-multi-seed-runner/
owner:
needs: rom
---

# E1.5.a Multi-seed run harness

## Goal
Move `MesenMatchStepTests.HeadlessRunReachesTheResultsScreen` into its own file
`HeadlessMatchRunTests.cs` and generalise it: start captures (all A5 captures with a start
snapshot), seeds (env `KUNIO_RUN_SEEDS`, default a few), step limit, pads on ports 1–4 optional.
For each run print the screen log and, on failure, the first unported routine with the movement
number (the message of `ClassicHeadlessHost`). End with a summary table "missing routine → number
of runs" — that table is the work list for E1.2/E1.3/E1.4.

## Verify
The test runs (it may fail while handlers are missing; mark it `[SkippableFact]` with a
`KUNIO_RUN_FULL=1` switch so the normal suite stays green) and the summary is printed.
