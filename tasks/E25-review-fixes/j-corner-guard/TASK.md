---
id: E25.j
title: Corner kick: opponents stay out of the corner pocket until the ball is in play
status: done
estimate: 60m
depends: E25.i
scope: src/Game.Core/Flow/CornerGuard.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicFieldEvents.cs; tests/Game.Core.Tests/Flow/CornerGuardTests.cs; tasks/E25-review-fixes/j-corner-guard/
owner:
assignee: claude
needs: 
---

# E25.j Corner kick: opponents stay out of the corner pocket

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
Developer 2026-12-15: at a corner an opponent could stand by the ball and take it at the kick. In a match with rules,
while sub-screen 6 runs a corner (`$5C` & $0C = $08, taker `$04D6` < $0A), every object of the other team is kept out
of the corner's pocket: between the goal line and the penalty area's front line, outside the area's Y range (answer of
the same day: by the penalty area). Geometry of the area from 03:B0AE / `ClassicAiTeam.FieldBand`: Y $60..$120, front
line X = $F8 − (Y − $60) / 8 on the left, $308 + (Y − $60) / 8 on the right. Corner = the ball's quarter (01:BE9F).

## Verify
```
python scripts/task.py test Game.Core.Tests "CornerGuardTests|HumanSetPieceTests|PauseFlowTests"
```

## Done when
- [ ] Random 6 v 6 matches: during corners no opponent is in the pocket; corners still end.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.j: …`.
