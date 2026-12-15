---
id: E25.g
title: A human keeper keeps his control in set pieces (except his own goal kick)
status: todo
estimate: 45m
depends: E25.f
scope: src/Game.Core/Flow/HumanSetPiece.cs; src/Game.Core/ClassicFieldEvents.cs; tests/Game.Core.Tests/Flow/HumanSetPieceTests.cs; tasks/E25-review-fixes/g-keeper-set-pieces/
owner:
assignee: claude
needs: 
---

# E25.g A human keeper keeps his control in set pieces

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
01:BE88 hands both keepers to the AI (`$065A/$065B` bit 7) for every set piece; animation command $F2 restores them
from `$068C/$068D` when it ends. In a match with rules (developer 2026-12-15, not the ROM) the keepers get their bits
back from `$068C/$068D` right after the setup, except the keeper who takes the set piece (`$04D6` = $0A/$0B).

## Verify
```
python scripts/task.py test Game.Core.Tests "HumanSetPieceTests"
```

## Done when
- [ ] Tests pass (human keepers are not the AI's during an outfield set piece; set pieces still end).
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.g: …`.
