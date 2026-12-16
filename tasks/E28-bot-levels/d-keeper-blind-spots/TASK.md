---
id: E28.d
title: Hard keepers close the blind spots (near post, far corner, ball behind), measured
status: todo
estimate: 90m
depends: E28.c
scope: src/Game.Core/; tests/Game.Core.Tests/; research/notes/AI.md; tasks/E28-bot-levels/d-keeper-blind-spots/
owner:
assignee: claude
needs: rom
---

# E28.d Keeper blind spots

## Goal
Own rules (not in the ROM) for Hard keepers, each kept only when E28.c's measurement shows fewer goals: the near post (a sharp angle),
the far corner (a ball across the goal), the ball behind a keeper who came out. Numbers and their effect in NOTES.md. Since E28.c the
keeper already walks to the crossing point of a powered shot and saves it by B, which covers the near post and the far corner for
shots; left: unpowered balls across, the ball behind a keeper out of its goal, rebounds while the keeper is down.

## Verify
`python scripts/task.py test Game.Core.Tests "BotKeeper"`; client smoke.
