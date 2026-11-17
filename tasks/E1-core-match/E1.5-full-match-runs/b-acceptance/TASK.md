---
id: E1.5.b
title: Acceptance: 20 seeds reach the results screen
status: todo
estimate: 60m
depends: E1.2, E1.3, E1.4, E1.5.a, E1.7
scope: tests/Game.Core.Tests/HeadlessMatchRunTests.cs; tasks/E1-core-match/E1.5-full-match-runs/b-acceptance/
owner:
needs: rom
---

# E1.5.b Acceptance run

Run the harness with ≥ 20 seeds from ≥ 3 start captures. Every run must reach $58 = 3. Any new
missing routine becomes a new leaf (propose it in `NOTES.md` with the evidence). When all pass,
turn the default seed set of the test into a regular (non-skipped) test with a step budget that
keeps the suite under a minute.
