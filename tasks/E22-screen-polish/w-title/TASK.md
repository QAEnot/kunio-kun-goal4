---
id: E22.w
title: Three-item title screen with original football art
status: done
estimate: 45m
depends: E22.v
scope: godot/Scripts/Boot/; godot/Art/; godot/Kunio.Client.csproj; data/text/; docs/DECISIONS.md; tasks/E22-screen-polish/w-title/; artifacts/
owner:
assignee: codex
needs:
---

# E22.w Title screen

## Goal
Show Игра, Настройки and Выход with original retro football art at launch.

## Context
The developer requested a new first screen. Keep the existing modes and diagnostics available.

## Read first
- BootMenuScreen, BootView, RomPicker.BootSmoke, UiScreenView, UiCanvas and the RU/EN text files.

## Steps
1. Group the previous game actions under Game, keep settings and connect Exit.
2. Add original title artwork and localize the menu.
3. Check navigation with and without game data, including developer actions and return.

## Do not
- Change game logic or commit ROM content or screenshots from a pack.

## Verify
- `python scripts/task.py test Game.Content.Tests "TextTests|FontTests"`
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1`

## Done when
- [ ] Navigation checks pass and localized previews have been inspected.
- [ ] NOTES.md records checks and decisions.
