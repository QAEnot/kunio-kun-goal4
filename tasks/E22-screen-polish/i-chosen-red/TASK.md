---
id: E22.i
title: Chosen menu items shown in red, as used teams; stats view of team select keeps the team
status: done
estimate: 45m
depends: E22.a, E20.g
scope: godot/Scripts/Ui/; godot/Scripts/Boot/RomPicker.cs (team select smoke check); tasks/E22-screen-polish/i-chosen-red/
owner:
assignee: claude
needs: 
---

# E22.i Chosen menu items shown in red, as used teams; stats view of team select keeps the team

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
In every menu the chosen value of a row is drawn in red, the way team select marks used teams; in team select's stats view up/down no longer change the chosen team.

## Context
The developer: "Выбранные пункты меню нужно как то индицировать - предлагаю перекрашивать в красный цвет на манер использованных команд" and "на экране статы надо дизейблить выбор".

## Read first
- `godot/Scripts/Ui/UiElements.cs` (option rows), the team select screen and its stats mode.

## Steps
1. The UI kit draws a row's chosen value in the used-team red.
2. Team select: up/down ignored while the stats are shown.
3. Screenshots.

## Do not
- Do not edit files outside `scope:`.
- Do not change the menus' order or texts.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes.

## Done when
- [ ] Chosen values are red in every menu; the stats view keeps the team.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.i: …`.
