---
id: E22.a
title: Every full-screen picture fills the window: height scale, side bars in the background colour
status: done
estimate: 60m
depends: 
scope: godot/Scripts/Ui/UiScreenView.cs; godot/Scripts/Settings/VideoApplier.cs; godot/Scripts/Ui/Screens/; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Debug/; godot/Scripts/Video/; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Net/NetMatchRunner.cs; src/Game.Presentation/Modern/ModernView.cs; tasks/E22-screen-polish/a-window-fill/
owner:
assignee: claude
needs: 
---

# E22.a Every full-screen picture fills the window: height scale, side bars in the background colour

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
Menus, intro and title, the presentation (ship), versus, halftime and the in-match full screens fill the window: the 256 x 240 picture scales to the window height with square pixels and the side bars take the screen's background colour (developer 2026-12-09).

## Context
Today `UiScreenView` and the match's console view draw a scaled texture with black bars. The developer: "Стартовые заставки отображаются не на весь экран. Предложение заполнить тем же цветом что и фон на экранах."

## Read first
- `godot/Scripts/Ui/UiScreenView.cs`, `godot/Scripts/Settings/VideoApplier.cs`; E18.b client captures (`--smoke` screenshots).

## Steps
1. List every full-screen picture of the client and how it is drawn today (NOTES table).
2. One rule for all: scale by height (integer when it fits, else nearest), square pixels; the bars take the screen's background colour (its BG palette colour 0 through the system palette, per frame: screens fade).
3. Screenshots of each screen in a 16:9 and a 4:3 window (`KUNIO_SCREENSHOTS`), before and after.

## Do not
- Do not edit files outside `scope:`.
- Do not re-layout screens for wide windows (decision 2026-12-09).

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes; screenshots show no black bars.

## Done when
- [x] Every listed screen fills the window with background-coloured bars; screenshots in NOTES.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E22.a: …`.
