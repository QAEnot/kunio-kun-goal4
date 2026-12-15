---
id: E25.p
title: The client's lead is RTT/2 + jitter + a small margin, not rounded up to whole steps
status: ready
estimate: 60m
depends: E25.o
scope: src/Game.Net/Client/Timing/ClientTiming.cs; src/Game.Net/Client/MatchClient.cs; tests/Game.Net.Tests/Client/Timing/ClientTimingTests.cs; tests/Game.Net.Tests/Simulation/NetplayStressTests.cs; docs/NETPLAY.md; tasks/E25-review-fixes/p-fractional-lead/
owner:
assignee: claude
needs: 
---

# E25.p Fractional lead

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
With early confirmation (E25.m) the confirmation of a step comes when the slowest input arrives, so every millisecond of the
clients' lead is a millisecond of mispredicted picture on every client. The target lead `ceil((RTT/2 + jitter) / step)` wastes half
a step on average. Target in thousandths of a step: (RTT/2 + jitter + 10 ms) / step; the deadline grace D still covers a late
packet, the half-step resend (E25.o) a lost one. Keep it only if the stand shows less depth without more late inputs or holds.

## Verify
```
python scripts/task.py test Game.Net.Tests "ClientTimingTests|NetplaySimulationTests|NetplayStressTests|ReconnectTests"
```

## Done when
- [ ] Tests pass; stress numbers before/after in `NOTES.md`; NETPLAY.md §6 updated.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.p: …`.
