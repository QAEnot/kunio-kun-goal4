---
id: E2.3
title: Determinism and speed of headless steps
status: blocked
estimate: 45m
depends: E1.5.a
scope: tests/Game.Core.Tests/HeadlessPerformanceTests.cs; tasks/E2-coverage/E2.3-determinism-performance/
owner:
needs: rom
---

# E2.3 Determinism and performance

## Goal
A test that (1) runs the same seeded headless match twice and through a mid-match
save/load (`ClassicMatch.SaveState/LoadState`) and requires identical hashes, (2) measures steps per
second in Release and prints it; the budget for a client is ≥ 20 logic steps per frame time
(60 Hz). Report allocation per step (`GC.GetAllocatedBytesForCurrentThread`) — the step should
not allocate; list the allocating call sites in `NOTES.md` as follow-ups.
