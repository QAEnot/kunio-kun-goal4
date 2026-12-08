---
id: E18.i
title: Match settings and weather as T358 02/86
status: in-progress
estimate: 60m
depends: E18.f
scope: godot/Scripts/Ui/Screens/MatchSettingsScreen.cs; godot/Scripts/Ui/Screens/MatchSettingsView.cs; godot/Scripts/Ui/Screens/WeatherScreen.cs; godot/Scripts/Ui/Screens/WeatherView.cs; tasks/E18-t358-screens/i-settings-weather/
owner: claude
assignee: claude
needs: 
---

# E18.i Match settings and weather as T358 02/86

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The settings page and the weather page match 02/86 pages 1 and 2: rows on a 16-px grid (headings y 35/99/163, rules and values of the weather at y 59..203), full-width rules.

## Context
E18.c NOTES "Match settings" and "Weather". The minutes stay 2/3/4/5 (developer did not take "1 мин").

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, the section of this screen and "Common to every menu screen".
- The pair `artifacts/e18c/settings.png` (top: T358, bottom: client) and the T358 TXT files in `artifacts/t358/screens/`.

## Steps
1. Move rows; "Покрытие поля" values on one row as T358.
2. Check both pages with the marker cursor.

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
- [ ] `status: done`, owner cleared, committed with `E18.i: …`.
