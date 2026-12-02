---
id: E14.s
title: Characters (sprites) on the locker room and the other menu screens
status: deferred
estimate: 60m
depends: E14.r
scope: godot/Scripts/Ui/; E14-new-ui/s-menu-sprites/
owner:
assignee: claude
needs: rom
---

# E14.s Characters (sprites) on the locker room and the other menu screens

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The menu screens that show characters in T358 show them (the locker room figures, the team select).

## Context
Developer, 2026-12-02: "6. Экраны раздевалки и другие меню со спрайтами должны отображаться с персонажами (можем отложить на потом)". Deferred by the developer.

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
