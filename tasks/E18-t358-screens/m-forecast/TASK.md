---
id: E18.m
title: Weather forecast as T358 02/88
status: in-progress
estimate: 60m
depends: E18.f
scope: godot/Scripts/Ui/Screens/ForecastScreen.cs; godot/Scripts/Ui/Screens/ForecastView.cs; tasks/E18-t358-screens/m-forecast/; data/text/ru.json; data/text/en.json
owner: claude
assignee: claude
needs: 
---

# E18.m Weather forecast as T358 02/88

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The forecast matches 02/88: "Label:" white at x 25 and the value at x 193 on a 24-px step (Влажность поля first), "Выход" at the bottom right, no field picture and no half line.

## Context
E18.c NOTES "Forecast 02/88". The client's extra "Лужи" row: keep it at the end (a client setting) unless the developer says otherwise.

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, the section of this screen and "Common to every menu screen".
- The pair `artifacts/e18c/forecast.png` (top: T358, bottom: client) and the T358 TXT files in `artifacts/t358/screens/`.

## Steps
1. Layout and texts; add Влажность поля.
2. Remove the picture; add "Выход" (A leaves).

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
- [ ] `status: done`, owner cleared, committed with `E18.m: …`.
