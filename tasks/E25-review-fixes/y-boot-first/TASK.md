---
id: E25.y
title: "Start-up: the boot menu first, no title screen"
status: todo
estimate: 45m
depends:
scope: godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Boot/BootMenuScreen.cs; godot/Scripts/Boot/ResetKey.cs; godot/Scripts/Ui/Screens/IntroView.cs; godot/Scripts/Ui/Screens/TitleView.cs; godot/Scripts/Ui/Screens/TitleScreen.cs; godot/Scenes/Ui/Title.tscn; godot/Scripts/Debug/FlowPilot.cs; docs/DECISIONS.md; tasks/E25-review-fixes/y-boot-first/
owner:
assignee: claude
needs:
---

# E25.y Start-up: the boot menu first, no title screen

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
Developer 2026-12-16: the first screen at start is the menu Играть / Сетевая игра / Настройки (also in release builds). Играть opens
the intro (the logo animation, the story page with the monk) and then the main menu (minibattle settings) at once; Сетевая игра opens
the network menu. The T358 title screen (black bars, credits, the walking player) is removed from the game.

## Context
Now: release builds jump from the boot menu to the intro once the pack loads (E14.g, `RomPicker.LoadPack`); the intro ends on the
title (E18.p, `TitleView`), Start there opens the main menu. Ctrl+R (E22.g) opens the title. The boot menu's cursor stays on
Настройки after the pack loads (Играть was disabled until then).

## Steps
1. `RomPicker.LoadPack`: no jump to the intro (the team editor's executable keeps its jump); the cursor goes to Играть.
2. `IntroView`: the end of the intro (or no intro image) opens `MainMenuView`. Delete `TitleView`, `TitleScreen`, `Title.tscn`.
3. `ResetKey.Reset`: opens the boot scene. `RomPicker._Ready`: the smoke runs once per process; back on the boot scene after it,
   the loaded data stays (the flow smoke's reset goes through the real boot menu).
4. `FlowPilot`: presses A on the boot menu; a reset must open the boot scene.
5. `docs/DECISIONS.md`: the decision line; the Ctrl+R line says the first screen.

## Do not
- Do not touch the pack's title image (`T358Title`, Game.Content): data only, no longer shown.

## Verify
Client build and smoke with `--smoke-flow --smoke-reset` (`scripts/Test-GodotClient.ps1 -Flow`).

## Done when
- [ ] Steps in, client builds, flow smoke with resets passes; `NOTES.md`; committed with `E25.y: …`.
