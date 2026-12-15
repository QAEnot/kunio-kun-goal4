---
id: E28.c
title: Keepers at Medium/Hard: decisions every step; Hard reads the keeper tables as the best class
status: blocked
estimate: 60m
depends: E28.a
scope: src/Game.Core/; tests/Game.Core.Tests/; research/notes/AI.md; tasks/E28-bot-levels/c-keeper-decisions/
owner: claude
assignee: claude
needs: rom, user
---

# E28.c Keeper decisions and best-class tables

## Goal
Every keeper the AI plays ($0A/$0B with `$0650+X` bit 7), in a match with rules:
- Medium and Hard: the decision timer `$0668+X` reloads every team step (03:8015 caps keepers at $22: one decision in two steps
  unless nearest to the ball);
- Hard: the class-indexed keeper tables read class 3 (`$04FD+X` bits 6-7 = 3): position spots 03:8901 (wider to the posts, further
  out), the dive gate 03:8AC4 ($FF: never skips the dive), the run-out distance 03:A597 ($40); the reaction's RNG mask 03:A79E reads
  row 2 (0: no random delay).
A measurement test (goals and keeper saves in CPU-vs-CPU matches, keepers Normal against Hard, the field at Normal) is the base of E28.d.

## Verify
`python scripts/task.py test Game.Core.Tests "BotKeeper|T358BotLevel|ClassicAi"`; client smoke.
