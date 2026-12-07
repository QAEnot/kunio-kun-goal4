---
id: E18.d
title: Characters (sprites) on the locker room and the other menu screens
status: todo
estimate: 60m
depends: E18.c
scope: godot/Scripts/Ui/; tasks/E18-t358-screens/d-menu-sprites/
owner:
assignee: claude
needs: rom
---

# E18.d Characters (sprites) on the locker room and the other menu screens

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The menu screens that show characters in T358 show them (the locker room figures, the team select).

## Context
Developer, 2026-12-02: "6. Экраны раздевалки и другие меню со спрайтами должны отображаться с персонажами (можем отложить на потом)". Deferred by the developer; moved from E14.s into E18 on 2026-12-07 (all non-game screens as in T358). E18.c rewrites or splits this card from its comparison.

## Read first
- The developer's message of 2026-12-02 (review after E14.g), quoted in Context.

## Steps
1. List the screens and the sprites; draw them from the CHR.

## Do not
- Do not change the original's behaviour in Core without a rule or setting that keeps the original's path.

## Verify
Filtered tests of the touched classes and `./scripts/Test-GodotClient.ps1` (developer, 2026-12-02: short runs).

## Done when
- [ ] Goal works; `NOTES.md` written; `status: done`.
