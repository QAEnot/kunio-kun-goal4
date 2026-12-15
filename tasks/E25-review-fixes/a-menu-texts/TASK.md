---
id: E25.a
title: Menu texts, visible room key, a confirmed default marked as picked
status: todo
estimate: 30m
depends: E22.q
scope: data/text/ru.json; data/text/en.json; godot/Scripts/Ui/Screens/JoinMenuScreen.cs; godot/Scripts/Ui/UiElements.cs; godot/Scripts/Ui/UiScreen.cs; godot/Scripts/Ui/Screens/MatchSettingsScreen.cs; godot/Scripts/Boot/RomPicker.cs; tasks/E25-review-fixes/a-menu-texts/
owner:
assignee: claude
needs: 
---

# E25.a Menu texts, visible room key, a confirmed default marked as picked

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
"Сложность ботов" instead of "Скорость ботов"; "Полоски вратаря" instead of "Шорты вратаря"; the room key is shown
as typed; A on a row's value that was not changed (e.g. "1" players, the default) marks it as picked (E22.o).

## Steps
1. Texts in `data/text/ru.json` (and the English counterparts).
2. `JoinMenuScreen`: no '*' mask for the key.
3. `UiElement.Pick()` (virtual, no-op), overridden by the elements with `Picked`; `UiScreen` calls it on A before the
   focus moves on.
4. The main menu smoke: A on the default "1" marks Team1Row as picked.

## Verify
Client build and the client smoke (`task.py finish`).

## Done when
- [ ] The four fixes visible; smoke passes.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.a: …`.
