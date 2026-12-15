---
id: E25.n
title: Netplay display pacing: no whole-queue drops, measured from the first drawn step
status: done
estimate: 90m
depends: E25.m
scope: tests/Game.Net.Tests/Simulation/NetplayStressTests.cs; godot/Scripts/Video/PpuFrameSource.cs; godot/Scripts/Net/NetMatchRunner.cs; docs/NETPLAY.md; tasks/E25-review-fixes/n-display-pacing/
owner:
assignee: claude
needs: 
---

# E25.n Netplay display pacing

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
E25.l's display model counted the frames before the first step as repeats; measure from the first drawn step. `NetMatchRunner`
drops its whole console-frame queue when it holds more than 6 frames (a 7-14 frame jump after a hold on a lossy link): drop only the
oldest, down to 3 (`PpuFrameSource.DropOldest`, sound writes kept). Measured first (corrected stand): repeats are 1-2 per 100 s at
RTT 40 on an even 60 Hz host, so a pacer with its own buffer is not needed now.

## Verify
```
python scripts/task.py test Game.Net.Tests "NetplayStressTests"
```

## Done when
- [ ] Tests pass; client builds; smoke passes; numbers in `NOTES.md`.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.n: …`.
