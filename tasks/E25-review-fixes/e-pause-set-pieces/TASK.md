---
id: E25.e
title: Pause during set pieces (throw-ins, corners, goal kicks)
status: todo
estimate: 45m
depends: E25.d
scope: src/Game.Core/Flow/PauseFlow.cs; src/Game.Core/ClassicMatchStep.cs; tests/Game.Core.Tests/Flow/PauseFlowTests.cs; tasks/E25-review-fixes/e-pause-set-pieces/
owner:
assignee: claude
needs: 
---

# E25.e Pause during set pieces

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
In a match with rules Start pauses also in sub-screen 6 (the set piece: throw-in, corner, goal kick), with the same
owner/countdown rules (E13.f). Not in the ROM (it pauses only in sub-screen 2): developer 2026-12-15. `$5C` is not
touched there (the set piece ends when it is 0); the step is skipped while paused.

## Verify
```
python scripts/task.py test Game.Core.Tests "PauseFlowTests"
```

## Done when
- [ ] Tests pass (a set piece pauses, holds the RAM, resumes after the countdown).
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.e: …`.
