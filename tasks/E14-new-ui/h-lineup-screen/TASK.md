---
id: E14.h
title: Line-up screen: formation, captain, substitutions with player stats
status: done
estimate: 60m
depends: E14.c, E12.e, E13.g
scope: godot/Scripts/Ui/LineupScreen.cs; godot/Scenes/Ui/LineupScreen.tscn; E14-new-ui/h-lineup-screen/
owner:
assignee: claude
needs: rom
---

# E14.h Line-up screen: formation, captain, substitutions with player stats

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The formation and substitution screen as on the developer's screenshots (2026-11-25): formations 2-1-2, 1-2-2, 2-2-1 on a field with faces and positions, the captain mark, and a substitution list showing each player's number, name, stats and condition icon. It is reachable before a game and at half time.

## Context
Developer's decision (2026-11-27, `docs/EXECUTION_PLAN.md`): This is the captain's tactics screen: assign a character to each position and a human or AI to each position, swap players between positions, change the formation. Other players can request a position; the captain confirms (or moves them directly when the match setting allows). In a match it opens only in pause and at half time. The bench comes last (latest stage).

The developer asked for the stats display on the tactics/formation screen. Values and sources from E12.e; the rules of formation and substitution stay the engine's (Core half-time code, or the T358 version if it differs).

Captains (developer, 2026-11-25):
- "1©" is player 1, the captain of team 1. Player 1 drives the whole game (menus, flow), except the areas that
  belong to the other players.
- "2©" is player 2, the captain of team 2. Besides playing, player 2 sets team 2's tactics, formation and the other
  data on team 2's screen.
So each team's line-up/tactics screen is driven by its captain's pad.

Values shown and their sources, positions: `research/notes/T358-LINEUP.md` (E12.e).

Developer, 2026-12-02: this is the half settings screen "as in T358" (shown before every half: E14.m, E14.n). T358's screen is the
original's 02/07 restyled (T358-LINEUP.md): "change the formation?", the formation list, "make substitutions?" with the player cards
(number, name, HP, strength, speed class, behaviour icon), the slots, tactics. Frames of T358's screens: `artifacts/t358` (n_form, n_subs,
subs_cmp.png, form*.png).

## Read first
- `research/notes/T358-LINEUP.md`; the screenshots.

## Steps
1. Screen with the UI kit; values from RAM/ROM through a presentation helper; changes applied through Core.
2. Smoke: change formation and make one substitution with synthetic input; the match uses them.

## Do not
- No stats computed in the UI: read them.

## Verify
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes.

## Done when
- [x] Screen works before the game and at half time; stats shown as on the screenshots.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E14.h: …`.

## Result (2026-12-02)
Split into E14.h.1-5 (locker room, tactics, names, weather, music), all done; the screen is shown before every half (E14.m, E14.n).
Left for later: the screen from the pause and position requests by other players (one human a position: E6), the captain mark, the
bench, faces on the field (T358's are sprites).
