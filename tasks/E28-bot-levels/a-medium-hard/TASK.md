---
id: E28.a
title: Medium and Hard bots: T358's bot speed patches in Core, names
status: done
estimate: 60m
depends: E14.d
scope: src/Game.Core/; src/Game.Net/; godot/Scripts/; data/text/; tests/Game.Core.Tests/; tests/Game.Net.Tests/; research/notes/T358.md; docs/DECISIONS.md; tasks/E28-bot-levels/
owner:
assignee: claude
needs: rom
---

# E28.a Medium and Hard bots

## Goal
`BotSpeed.Fast`/`Turbo` become `Medium`/`Hard` (RU "Средние"/"Крутые") and play as T358 plays bot speed 1/2 in a match with rules;
`MatchStarter` no longer rejects them. Normal and the classic game stay the original.

## Context
T358's readers of `$070B` (2026-12-15): bank $0A the menu (stores), bank $40 $84F6 the information text, and two gameplay patches:
- 06:99FC (planar vector, `ClassicPlanarMotion`) calls 16:9C20: a player with `$0650+X` bit 7 (AI) gets the vector table 06:9A57
  with each non-zero component's integer part +1 (speed 0 or 2, and the set-piece taker `$59` = 6, X = `$04D6`), +3 (speed 1).
- 03:8D9E and 03:98CC (`STA $0479,X`) call 07:A985: at speed 2 the action $21 becomes $1D (movement 06:8437, profile 5), for field
  players and for keepers with `$067C+X` != 0, not for the set-piece taker.

## Verify
`python scripts/task.py test Game.Core "BotLevel|PlanarMotion|MatchConfig|MatchStarter"`, `Game.Net "Lobby"`; client smoke.
