---
id: E22.o
title: Menu values in their old colours; a value the player picked is marked (dotted underline, pale tone)
status: todo
estimate: 30m
depends: E22.e
scope: godot/Scripts/Ui/; godot/Scripts/Boot/RomPicker.cs; tasks/E22-screen-polish/o-picked-mark/
owner:
assignee: claude
needs: 
---

# E22.o Menu values in their old colours; a value the player picked is marked

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
Developer (2026-12-09): E22.i made every chosen value red, also values nobody picked (defaults). Back to the colours before
E22.i (chosen value white, the others teal; T358's bright rows white). Only a value the player changed on this screen is
marked: a dotted underline and a slightly different tone of the default white.

## Steps
1. `UiColors.Choice` without red; `UiColors.Picked` (pale tone) and `UiCanvas.PickedMark`.
2. `UiOptionRow`, `UiOptionGrid`, `UiToggle`, `UiValueRow`: `Picked` set by `Step`; drawn with the mark.
3. Own drawing: match settings half time, tactics plan values, settings key names.

## Do not
- Do not change the red of used teams and of warnings.

## Done when
- [ ] Untouched values are white/teal as before E22.i; a picked value has the mark.
- [ ] `NOTES.md` written; client smoke passes.
