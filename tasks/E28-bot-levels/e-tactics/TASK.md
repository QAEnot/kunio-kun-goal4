---
id: E28.e
title: Bots read the game and change tactics by level
status: blocked
estimate: 120m
depends: E28.c
scope: src/Game.Core/; tests/Game.Core.Tests/; tasks/E28-bot-levels/e-tactics/
owner:
assignee: claude
needs: user
---

# E28.e Tactics by level

## Goal
The developer (2026-12-16): bots should read the game and change tactics depending on the level. The original AI reads the score only
for a keeper holding the ball (03:A106, `ScoreLead`); everything else would be own rules. Blocked on what to read (score and time,
the opponent's way of scoring, the shots that beat the keeper) and what to change (formation, pressing, shooting, passing).

## Verify
A measurement in `BotKeeperTests`-style CPU matches; `python scripts/task.py test Game.Core.Tests "<filter>"`; client smoke.
