---
id: E18.k
title: Information screen (T358 02/89)
status: in-progress
estimate: 60m
depends: E18.j
scope: godot/Scripts/Ui/Screens/InformationScreen.cs; godot/Scripts/Ui/Screens/InformationView.cs; godot/Scripts/Ui/Screens/LockerRoomScreen.cs; godot/Scripts/Ui/Screens/LockerRoomView.cs; godot/Scenes/; godot/Scripts/Debug/FlowPilot.cs; tasks/E18-t358-screens/k-information/; data/text/ru.json; data/text/en.json
owner: claude
assignee: claude
needs: 
---

# E18.k Information screen (T358 02/89)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The locker room's "Информация" is enabled and opens a read-only screen as 02/89: mode, SELECT switching, players, half time, bot speed, "Текущий матч:" with the score, "Выход".

## Context
Developer, 2026-12-07: add the screen. E18.c NOTES "Information 02/89"; capture `artifacts/t358/screens/locker/locker-34-0289-row4.png`.

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, "Information 02/89".
- `ForecastScreen.cs` / `ForecastView.cs` (a read-only sub-screen of the locker room).

## Steps
1. Screen and view like the forecast; texts in `Strings` (RU, EN).
2. Enable the item; A on "Выход" or B returns.
3. Add Information to FlowPilot's locker tour.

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
- [ ] `status: done`, owner cleared, committed with `E18.k: …`.
