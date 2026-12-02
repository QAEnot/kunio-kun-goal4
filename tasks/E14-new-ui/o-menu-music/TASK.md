---
id: E14.o
title: Menu music as in the original; the chosen tune plays in the menus
status: done
estimate: 60m
depends: E14.h.5
scope: godot/Scripts/Audio/; godot/Scripts/Ui/; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Boot/RomPicker.cs; E14-new-ui/o-menu-music/
owner:
assignee: claude
needs: rom
---

# E14.o Menu music as in the original; the chosen tune plays in the menus

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The new menus play the original's tunes: from the start of the game, in the menus, and after a music choice the chosen tune; the match starts it again at the kickoff.

## Context
Developer, 2026-12-02: "1. Музыка с самого начала игры как в оригинале 2. Музыка в меню как в оригинале 3. Музыка в меню после выбора музыки - играет выбранная, при старте матча выбранная начинается заново."

## Read first
- The developer's message of 2026-12-02 (review after E14.g), quoted in Context.

## Steps
1. One menu player across screens (the original's driver).
2. Tunes per screen from the original (title $01, menus $02, results $0B).
3. The locker room plays the chosen tune.

## Do not
- Do not change the original's behaviour in Core without a rule or setting that keeps the original's path.

## Verify
Filtered tests of the touched classes and `./scripts/Test-GodotClient.ps1` (developer, 2026-12-02: short runs).

## Done when
- [ ] Goal works; `NOTES.md` written; `status: done`.
