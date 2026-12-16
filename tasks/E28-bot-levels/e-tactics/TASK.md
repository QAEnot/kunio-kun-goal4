---
id: E28.e
title: Bots read the game and change tactics by level
status: done
estimate: 120m
depends: E28.c
scope: src/Game.Core/; tests/Game.Core.Tests/; tasks/E28-bot-levels/e-tactics/
owner:
assignee: claude
---

# E28.e Tactics by level

## Goal
The developer (2026-12-16): bots should read the game and change tactics depending on the level. The original AI reads the score only
for a keeper holding the ball (03:A106, `ScoreLead`); everything else would be own rules. Definition (developer, 2026-12-16):
- dangerous players: the neighbouring bots join the attack on a dangerous player with the ball;
- score and time: the nearer the match's end, the more active the bots; a team ahead drops back into defence more, a team behind
  attacks regardless of positions.

Done in `Flow/BotTactics.cs` (after 03:81A9, the original's orders only); measurements in NOTES.md.

## Verify
A measurement in `BotKeeperTests`-style CPU matches; `python scripts/task.py test Game.Core.Tests "<filter>"`; client smoke.
