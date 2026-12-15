---
id: E25.n
title: Netplay display pacing: no whole-queue drops, measured from the first drawn step
status: ready
estimate: 90m
depends: E25.m
scope: tests/Game.Net.Tests/Simulation/NetplayStressTests.cs; src/Game.Net/Client/FramePacer.cs; tests/Game.Net.Tests/Client/FramePacerTests.cs; godot/Scripts/Net/NetMatchRunner.cs; docs/NETPLAY.md; tasks/E25-review-fixes/n-display-pacing/
owner:
assignee: claude
needs: 
---

# E25.n Netplay display pacing

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
E25.l's display model counted the frames before the first step as repeats; measure from the first drawn step. `NetMatchRunner`
drops its whole console-frame queue when it holds more than 6 frames (a 7-14 frame jump after a hold on a lossy link) and shows
frames as soon as they come (no slack for a step that runs one host frame late). An engine-free `FramePacer` decides per host frame
how many queued console frames to consume: the NES frames due, one repeat when the queue is empty (no debt), one extra frame at most
once a second when the queue never fell under 2 in that second (latency trimmed frame by frame), never a whole-queue drop.
The runner and the stress stand use it.

## Verify
```
python scripts/task.py test Game.Net.Tests "FramePacerTests|NetplayStressTests"
```

## Done when
- [ ] Tests pass; client builds; smoke passes; numbers in `NOTES.md`.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.n: …`.
