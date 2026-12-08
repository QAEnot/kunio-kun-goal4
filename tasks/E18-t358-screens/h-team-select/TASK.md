---
id: E18.h
title: Team select as T358 02/85
status: in-progress
estimate: 60m
depends: E18.f
scope: godot/Scripts/Ui/Screens/TeamSelectScreen.cs; godot/Scripts/Ui/Screens/TeamSelectView.cs; tasks/E18-t358-screens/h-team-select/; godot/Scripts/Ui/UiCanvas.cs, godot/Scripts/Ui/UiScreenView.cs (the tab colour, UiObject.Facing); godot/Scripts/Ui/MenuSprites.cs (Facing)
owner: claude
assignee: claude
needs: rom, user
---

# E18.h Team select as T358 02/85

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The team select matches 02/85: header with the mode options ("Минибаттл (+от)(+пк)"), list columns and rows, the score at y 163, four players of the chosen teams and the ball at the bottom, markers "1"/"2".

## Context
E18.c NOTES "Team select 02/85". The emulator draws the team names with wrong tiles: ask the developer for a screenshot of 02/85 from his emulator for the list's text.

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, the section of this screen and "Common to every menu screen".
- The pair `artifacts/e18c/teamselect.png` (top: T358, bottom: client) and the T358 TXT files in `artifacts/t358/screens/`.

## Steps
1. Ask the developer for a 02/85 screenshot (list text, header row).
2. Layout and colours; header string from the mode flags.
3. Players: objects 0, 1, 10, 11 (type 0, frames 00 / 50) with the chosen teams' heads, the ball, via `MenuSprites`.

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
- [ ] `status: done`, owner cleared, committed with `E18.h: …`.
