---
id: E14.b
title: Main menu: players per team, CPU, modes, overtime/penalties, SELECT switch, host
status: todo
estimate: 60m
depends: E14.a, E13.a
scope: godot/Scripts/Ui/MainMenu.cs; godot/Scenes/Ui/MainMenu.tscn; E14-new-ui/b-main-menu/
owner:
assignee: claude
needs: 
---

# E14.b Main menu: players per team, CPU, modes, overtime/penalties, SELECT switch, host

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The main menu as on screenshot `0EiToiAia7`: Team 1 / Team 2 players 1-6 or CPU (CPU vs CPU allowed); mode Minibattle (+penalties, +overtimes) / PK tournament / PK training; player switch on SELECT; host choice (1P/2P, with the series score). It fills a `MatchConfig`.

## Context
Developer's answers of 2026-12-01 (`docs/EXECUTION_PLAN.md`) override the text below where they differ: SELECT switches the player (captain / goalkeeper) only in 1 vs 1 and 1 vs CPU; in other modes SELECT in play chooses the throw-in / goal-kick receiver, and held 10 s in pause gives the player to the bot.

Replaces the boot "Play" flow into the original title (E4.8) for players; Options stays reachable.

## Read first
- E14.a kit; `MatchConfig` (E13.a).

## Steps
1. Build the screen; bind every row to `MatchConfig`; next → team select (E14.c).
2. Smoke: navigate all rows with synthetic input and check the resulting config.

## Do not
- Do not start the original title screen from here.

## Verify
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes.

## Done when
- [ ] All options of the screenshot work and fill the config.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E14.b: …`.
