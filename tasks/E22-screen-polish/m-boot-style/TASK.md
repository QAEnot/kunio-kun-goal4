---
id: E22.m
title: Boot screen and remaining dialogs in the game's style
status: done
estimate: 60m
depends: E22.l
scope: godot/Scripts/Boot/; godot/Scripts/Input/RebindDialog.cs; godot/Scenes/; data/text/; data/font/extra.json; tests/Game.Content.Tests/FontTests.cs; tasks/E22-screen-polish/m-boot-style/
owner:
assignee: claude
needs: 
---

# E22.m Boot screen and remaining dialogs in the game's style

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
The boot screen (pack and ROM choice, "Network game…") and the remaining Godot dialogs (rebinding) use the UI kit, so no screen of the client shows Godot controls.

## Context
The developer: "Обернуть все меню в стилистику игры."

## Read first
- `godot/Scripts/Boot/RomPicker.cs`, `godot/Scenes/Boot.tscn`, `godot/Scripts/Input/RebindDialog.cs`.

## Steps
1. List every remaining Godot-control screen or dialog (NOTES).
2. Rebuild them with the UI kit; the file dialog for a ROM may stay native.
3. The smoke's boot checks still pass; screenshots.

## Do not
- Do not edit files outside `scope:`.
- Do not change pack loading.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes.

## Done when
- [ ] No Godot-control screen remains except the native file dialog.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.m: …`.
