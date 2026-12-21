---
id: E22.z
title: Show the intro once before the title and open Minibattle setup directly
status: done
estimate: 20m
depends: E22.y
scope: godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Ui/Screens/IntroView.cs; godot/Scripts/Video/SceneTransition.cs; godot/Scripts/Debug/FlowPilot.cs; docs/DECISIONS.md; tasks/E22-screen-polish/z-startup-intro/; artifacts/E22z/
owner:
assignee: codex
needs:
---

# E22.z Startup intro

## Goal
Show the logo and story before the title. Minibattle opens the existing local setup directly.

## Context
E22.y has the five requested game actions. Play currently opens Intro before MainMenu.

## Read first
- E22 GROUP.md, RomPicker, IntroView, IntroScreen, MainMenuView, SceneTransition and FlowPilot.

## Steps
1. Use the existing intro once on startup when present, preserving editor and join shortcuts.
2. Link Minibattle to MainMenu and update the flow check.

## Do not
- Change menu layouts, other modes, intro timing or match rules.

## Verify
- `python scripts/task.py test Game.Content.Tests "TextTests|FontTests"`
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1 -Shots ../../artifacts/E22z`

## Done when
- [ ] Flow checks and screenshots confirm the order through local setup.
- [ ] NOTES.md records checks and decisions.
