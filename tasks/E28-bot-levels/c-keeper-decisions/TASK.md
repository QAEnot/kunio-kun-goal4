---
id: E28.c
title: Keepers at Medium/Hard read a shot (B in the right frame) with the catch rate as the level's regulator
status: in-progress
estimate: 90m
depends: E28.a
scope: src/Game.Core/; tests/Game.Core.Tests/; research/notes/AI.md; tasks/E28-bot-levels/c-keeper-decisions/
owner: claude
assignee: claude
needs: rom
---

# E28.c Keepers read shots

## Goal
Every keeper the AI plays ($0A/$0B with `$0650+X` bit 7, `$067C+X` clear) at Medium and Hard, in a match with rules (developer,
2026-12-16):
- a powered shot (ball movement 5) coming at it: walk to the point where it crosses the keeper's X, and `Flow.BotKeepers.Lead` steps
  before it gets there play the B save: jump $54 (B in the air; the original's best-class close save) or dive $3E toward the point;
  both knock the ball away (06:AF36) without the power duel 06:AF63 and without HP lost;
- the catch (the original AI) is kept only by the level's regulator: Medium while the duel is lost by at most 24, Hard never for a
  powered ball.
The first direction (decisions every step, best-class tables) measured worse and is dropped (NOTES.md).

## Verify
`python scripts/task.py test Game.Core.Tests "BotKeeper|T358BotLevel|ClassicAi"`; client smoke.
