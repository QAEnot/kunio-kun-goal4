---
id: E36.a
title: Start the single-player classic Japan career from the boot menu
status: todo
estimate: 60m
depends:
scope: tasks/E36-career/; src/Game.Core/; tests/Game.Core.Tests/; godot/Scripts/; godot/Scenes/Ui/; data/text/; scripts/Test-GodotClient.ps1
owner:
assignee: codex
needs:
---

# E36.a Classic career

## Goal
Developer request, 2026-12-20. A playable offline career with the local pack and modern UI.

## Context
Use the existing original rules, with no new mode in network MatchConfig.

## Read first
ClassicMenuScreen2, ClassicMenuScreen0E, ClassicMenuScreen0F, ClassicMatchFlow, RomPicker and MatchRunner.

## Steps
1. Reuse verified selection, tally and draw logic. Checkpoint between games.
2. Connect boot, localized selection, Japan line-up and the classic match loop.
3. Exercise progression, restart and client navigation.

## Do not
No changes to online rules or distribution. Leave New Challenge for later.

## Verify
Run Game.Core.Tests filtered on ClassicCareer and affected menus, build the client and run Godot smoke.

## Done when
- [ ] Offline career is reachable, progression is tested and notes describe remaining work.

