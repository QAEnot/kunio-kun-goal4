---
id: E18.g
title: Main menu as T358 02/81
status: in-progress
estimate: 60m
depends: E18.f
scope: godot/Scripts/Ui/Screens/MainMenuScreen.cs; godot/Scripts/Ui/Screens/MainMenuView.cs; tasks/E18-t358-screens/g-main-menu/; godot/Scripts/Ui/UiElements.cs; godot/Scripts/Ui/MenuSprites.cs; data/text/ru.json; data/text/en.json; src/Game.Core/Sprites/T358SpriteImage.cs; tests/Nes.Oracle.Tests/T358SpriteImageTests.cs; research/notes/T358-SPRITES.md
owner: claude
assignee: claude
needs: rom
---

# E18.g Main menu as T358 02/81

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The main menu matches 02/81: rows and spacing, "Команда1" values all white, mode texts "РК:Турнирные" / "РК:Тренировка", the boy with the ball between "Нет" and "Да", the framed "★★★ Версия T358 ★★★" box at the bottom.

## Context
E18.c NOTES "Main menu 02/81". Developer, 2026-12-07: take "РК:Турнирные / РК:Тренировка". The boy is a type-0 player frame with the ball (already in the pack).

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, the section of this screen and "Common to every menu screen".
- The pair `artifacts/e18c/mainmenu.png` (top: T358, bottom: client) and the T358 TXT files in `artifacts/t358/screens/`.

## Steps
1. Move rows to the T358 y − 8 positions; colours as T358.
2. Draw the boy (object 0 type 0 frame 0, team from the TXT) and the ball via `MenuSprites`.
3. The version box (text in `Strings`, RU and EN).

## Do not
- Do not edit files outside `scope:`.
- Do not commit anything read from a ROM (E8 rule): hack graphics and texts come from the local pack.

## Verify
```
. ./scripts/Use-Godot.ps1; dotnet build godot/Kunio.Client.csproj
./scripts/Test-GodotClient.ps1 -Shots artifacts/client/screens
```
Then compare the new `flow-*` shot of the screen with the T358 capture (or rebuild the pair in `artifacts/e18c/`, E18.c NOTES).
Expected: flow ok; the screen's shot matches the E18.c table (positions within 1-2 px).

## Done when
- [ ] Goal works; `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E18.g: …`.
