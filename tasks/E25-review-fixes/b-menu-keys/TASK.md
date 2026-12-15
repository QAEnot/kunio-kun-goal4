---
id: E25.b
title: Fixed menu keys (arrows, Enter, Backspace, Space) and no gamepad chatter
status: todo
estimate: 40m
depends: E25.a
scope: godot/Scripts/Input/PadReader.cs; godot/Scripts/Ui/UiScreenView.cs; godot/Scripts/Boot/RomPicker.cs; tasks/E25-review-fixes/b-menu-keys/
owner:
assignee: claude
needs: 
---

# E25.b Fixed menu keys and no gamepad chatter

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
On every UI screen pad 0 also reads arrows = d-pad, Enter = Start, Space = A, Backspace = B (developer 2026-12-15;
Esc stays the settings key), unless the player bound that key to some pad. A gamepad's stick/d-pad axis does not
count one press several times.

## Steps
1. `PadReader.MenuKeys` (default false): the fixed keys OR-ed into pad 0 when not bound anywhere.
2. Stick hysteresis: a direction turns on at 0.5 and off below 0.3 (a value hovering at the threshold chattered).
3. `UiScreenView` readers set `MenuKeys`.

## Verify
Client build and the client smoke (`task.py finish`).

## Done when
- [ ] Menus work with the fixed keys whatever the bindings; smoke passes.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.b: …`.
