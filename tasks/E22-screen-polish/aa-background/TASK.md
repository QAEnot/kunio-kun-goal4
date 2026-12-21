---
id: E22.aa
title: Use the Minibattle setup background across the client
status: done
estimate: 25m
depends: E22.z
scope: godot/Scripts/Boot/BootMenuScreen.cs; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Ui/UiScreenView.cs; godot/Scripts/Ui/Screens/IntroView.cs; godot/Scripts/Video/Backdrop.cs; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Net/NetMatchRunner.cs; godot/Scripts/Settings/VideoApplier.cs; docs/DECISIONS.md; tasks/E22-screen-polish/aa-background/; artifacts/E22aa/
owner:
assignee: codex
needs:
---

# E22.aa Shared background

## Goal
Use the Minibattle setup background on every game screen and in empty window margins.

## Context
Most screens already use UiColors.Background. The boot menus, intro logo and some window margins use other colours.

## Read first
- E22 GROUP.md, UiCanvas, UiScreenView, BootMenuScreen, IntroView, Backdrop and both match runners.

## Steps
1. Use the existing UI palette for menu backgrounds and the intro backdrop.
2. Share the same colour in the window margins. Preserve fades and the fill frame.
3. Check rendered backgrounds and full scene transitions.

## Do not
- Change layouts, foreground art, match rules or pack files.

## Verify
- `python scripts/task.py test Game.Content.Tests "TextTests|FontTests"`
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1 -Shots ../../artifacts/E22aa`

## Done when
- [ ] Background colours match the Minibattle reference.
- [ ] NOTES.md records checks and decisions.
