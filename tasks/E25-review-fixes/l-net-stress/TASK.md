---
id: E25.l
title: Netplay smoothness: a stress stand with bad links and wild pads, baseline numbers
status: ready
estimate: 90m
depends: E25.k
scope: tests/Game.Net.Tests/Simulation/NetplayStressTests.cs; tests/Game.Net.Tests/Simulation/NetplaySimulationTests.cs; tasks/E25-review-fixes/l-net-stress/
owner:
assignee: claude
needs: 
---

# E25.l Netplay smoothness: a stress stand, baseline numbers

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
The developer (2026-12-15): the 2nd player is jerky with many rollbacks at ping 36-40; the game must stay smooth at any ping;
rewriting the server (even in Go) is allowed, but only after the present netcode is measured and optimised. Test: every player
presses unexpected combinations, ping 100-120 each, different packet loss.

A stress test over the in-memory network (E5.i stand): 12 humans (6 v 6), RTT 100-120 ms (one-way 50-60 + jitter), loss 0-10 %
per player, wild pads (combinations changing every 1-6 steps, A+B, diagonals, taps). Measured per client and printed (the
baseline for the optimisation leaves):
- held steps (freezes) and the longest hold; clock re-bases;
- rollbacks, re-simulated steps, the rollback depth (mean, max);
- shown mispredictions: steps whose first simulation differs from the confirmed one, and the largest object jump (px);
- late inputs at the server (the own press replaced by a prediction);
- the display queue of the Godot runner modelled at 60 Hz (frames repeated, frames dropped).
Also a low-ping row (RTT 36-40, the developer's case).

## Verify
```
python scripts/task.py test Game.Net.Tests "NetplayStressTests"
```

## Done when
- [ ] Tests pass (no desync); numbers in `NOTES.md`.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.l: …`.
