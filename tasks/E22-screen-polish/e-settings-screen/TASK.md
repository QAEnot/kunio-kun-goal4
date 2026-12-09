---
id: E22.e
title: Settings screen in the game's style (NES UI kit) with the animated cheerleader
status: todo
estimate: 60m
depends: E22.h
scope: godot/Scripts/Ui/; godot/Scripts/Settings/; godot/Scenes/; data/text/; tasks/E22-screen-polish/e-settings-screen/
owner:
assignee: claude
needs: 
---

# E22.e Settings screen in the game's style (NES UI kit) with the animated cheerleader

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
The Options scene (Godot controls) is replaced by a screen built with the UI kit: every setting of `ClientSettings` (video, sound, controls with rebinding, language), saved as today; T358's cheerleader (menu object, E18.d) animates in a corner.

## Context
The developer: "Экран с настройками добавить в игру с сохранением стилистики игры … можно добавить женский спрайт анимации в какое-нибудь место."

## Read first
- `godot/Scenes/Options.tscn` and its script; `godot/Scripts/Ui/UiElements.cs`, `MenuSprites.cs`; E18.d NOTES (cheerleader frames).

## Steps
1. A UI-kit screen with the same settings and RU/EN texts.
2. The cheerleader animation from the pack's menu sprites.
3. Screenshots; the smoke's OPTIONS check still passes.

## Do not
- Do not edit files outside `scope:`.
- Do not change the settings file format.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes (OPTIONS ok).

## Done when
- [ ] The settings screen is in the game's style with the cheerleader; screenshots in NOTES.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.e: …`.
