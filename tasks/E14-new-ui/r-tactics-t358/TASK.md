---
id: E14.r
title: Tactics as in T358: characters assigned to field positions, faces, then bot behaviour
status: todo
estimate: 60m
depends: E14.h.2
scope: godot/Scripts/Ui/Screens/; src/Game.Core/Flow/; E14-new-ui/r-tactics-t358/
owner:
assignee: claude
needs: rom
---

# E14.r Tactics as in T358: characters assigned to field positions, faces, then bot behaviour

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The formation/substitution screen works as T358's: a substitution assigns the chosen character to a field position, assigned characters are disabled for the cursor, only the others remain; faces of the characters on the field (or a place for them); after the line-up the bot behaviour screen (T358 reference) opens, also when no bot plays.

## Context
Developer, 2026-12-02: "5. Экран смены расстановки и замены сделать по аналогии с Т358. Должны быть головы персонажей (либо в будущем это учтём), замены делаются путём назначения выбранного персонажа на полевую позицию. После назначения персонаж дизейблится для выбора курсором и остаются только не выбранные. После завершения расстановки должно открыться следующее меню с настройкой поведения для ботов (даже если их нет в матче, на случай если вдруг они появятся) референс т358". The original 02/07 has a tactics state 5 (T358-LINEUP.md).

## Read first
- The developer's message of 2026-12-02 (review after E14.g), quoted in Context.

## Steps
1. Run T358's 02/87 through the substitutions and the tactics state; record its order and bytes.
2. Rework TacticsScreen; add the bot behaviour screen writing 02/07's tactics bytes.
3. Faces: the original's face tiles (05:BD38) if they can be drawn, else a placeholder.

## Do not
- Do not change the original's behaviour in Core without a rule or setting that keeps the original's path.

## Verify
Filtered tests of the touched classes and `./scripts/Test-GodotClient.ps1` (developer, 2026-12-02: short runs).

## Done when
- [ ] Goal works; `NOTES.md` written; `status: done`.
