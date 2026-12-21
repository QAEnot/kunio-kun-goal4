---
id: E22.y
title: Five actions on the Game screen
status: done
estimate: 25m
depends: E22.x
scope: godot/Scripts/Boot/; data/text/; docs/DECISIONS.md; tasks/E22-screen-polish/y-game-menu/; artifacts/E22y/
owner:
assignee: codex
needs:
---

# E22.y Game menu

## Goal
Show Минибаттл, Классическая карьера, Сетевая игра, Статистика and Назад in that order.

## Context
E22.w placed developer tools and pack status alongside the normal actions in the Game submenu.

## Read first
- E22 GROUP.md, E22.w NOTES.md, BootMenuScreen, RomPicker.BootSmoke and the RU/EN text tables.

## Steps
1. Use the same five entries in both builds and keep diagnostics available separately.
2. Match the title screen highlight and adjust mouse targets.
3. Check both languages, actions and missing content.

## Do not
- Change game rules, the title artwork or the available local match modes.

## Verify
- `python scripts/task.py test Game.Content.Tests "TextTests|FontTests"`
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1` with KUNIO_SCREENSHOTS set.

## Done when
- [ ] Both lists and navigation pass smoke and the captured screens are reviewed.
- [ ] NOTES.md records implementation decisions and checks.
