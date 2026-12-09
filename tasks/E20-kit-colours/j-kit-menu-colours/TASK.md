---
id: E20.j
title: Locker room "Kit" menu: Shirt / Shorts items (field and keeper) changed with Left/Right, clash warning
status: done
estimate: 45m
depends: E20.i
scope: godot/Scripts/Ui/Screens/KitScreen.cs; godot/Scripts/Ui/Screens/KitView.cs; godot/Scripts/Ui/Screens/LockerRoomView.cs; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Debug/FlowPilot.cs; data/text/; tasks/E20-kit-colours/j-kit-menu-colours/
owner:
assignee: claude
needs: rom
---

# E20.j Locker room "Kit" menu: Shirt / Shorts items changed with Left/Right

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The "Kit" menu lists "Shirt", "Shorts", "Keeper shirt", "Keeper shorts" with swatches; Up/Down move, Left/Right change
the colour (T358's table, E20.h) at once and save it; a figure shows the kit; a warning line shows while the kit
clashes with the opponent's.

## Context
Developer, 2026-12-09: "I never understood how to change it there": today the menu lists only the named kits of the
packs (usually just the default). Named variants are dropped from this menu (packs' kits stay for the no-T358 path).

## Read first
- `godot/Scripts/Ui/Screens/KitScreen.cs`, `KitView.cs`; E20.h NOTES.

## Steps
1. Four items with swatches, Left/Right with a wrap; B or A on "Back" returns to the locker room.
2. Changes write the pick (E20.h) and save it; the clash line (RU/EN).
3. Smoke: the menu opens, a change is logged and saved.

## Do not
- Do not edit files outside `scope:`.

## Verify
```
./scripts/Test-GodotClient.ps1 -Flow
```

## Done when
- [x] The kit can be changed in the menu with Left/Right, the change is saved, a clash is shown.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E20.j: …`.
