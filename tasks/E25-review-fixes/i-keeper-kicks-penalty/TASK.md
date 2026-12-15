---
id: E25.i
title: A goalkeeper taking a penalty kicks instead of catching
status: todo
estimate: 45m
depends: E25.h
scope: src/Game.Core/Flow/Penalties.cs; src/Game.Core/ClassicAiTeam.cs; tests/Game.Core.Tests/Flow/PenaltiesTests.cs; tasks/E25-review-fixes/i-keeper-kicks-penalty/
owner:
assignee: claude
needs: 
---

# E25.i A goalkeeper taking a penalty kicks instead of catching

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
03:B0AE sets `$067C+X` = 0 (keeper in his zone) for both keepers while `$57` bit 5 (shootout), so a goalkeeper who
kicks (T358's sixth kicker, or a human keeper) uses the keeper's contexts and catches the ball (06:AD41 category 6,
`$5C` = $40 ends the kick). With rules, after B0AE the kicking keeper (`$05CC` & $0F) gets $80 (a keeper outside his
zone: field contexts 04:B505, field contact). Developer 2026-12-15.

## Verify
```
python scripts/task.py test Game.Core.Tests "PenaltiesTests|HumanPenaltyTests"
```

## Done when
- [ ] Tests pass; a CPU shootout's keeper kicks never end by the kicker's catch.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.i: …`.
