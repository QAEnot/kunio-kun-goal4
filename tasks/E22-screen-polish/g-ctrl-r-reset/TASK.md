---
id: E22.g
title: Ctrl+R resets to the title screen (netplay: leave the room after a confirmation)
status: todo
estimate: 30m
depends: E22.k
scope: godot/Scripts/; data/text/; tasks/E22-screen-polish/g-ctrl-r-reset/
owner:
assignee: claude
needs: 
---

# E22.g Ctrl+R resets to the title screen (netplay: leave the room after a confirmation)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
Ctrl+R anywhere drops the current match or menu and starts again at the title screen, as the console's Reset (decision 2026-12-09); in a network game it asks first and leaves the room.

## Context
The developer: "Добавить сброс на комбинацию контрол + R".

## Read first
- `godot/Scripts/Boot/RomPicker.cs` (title flow), `KunioSession`, `NetSession.Leave`.

## Steps
1. A global input handler (autoload or the root scene).
2. Reset of the session state the menus keep (`MatchKitChoice`, config).
3. Smoke: reset from a menu and from a match.

## Do not
- Do not edit files outside `scope:`.
- Do not reload the pack (the data stays loaded).

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes.

## Done when
- [ ] Ctrl+R returns to the title screen from anywhere.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.g: …`.
