---
id: E13.h
title: Played teams are marked per side
status: done
estimate: 30m
depends: E13.c
scope: src/Game.Core/Flow/Series.cs; tests/Game.Core.Tests/Flow/SeriesTests.cs; godot/Scripts/Ui/Screens/TeamSelectScreen.cs; godot/Scripts/Boot/RomPicker.cs; E13-game-flow/h-used-per-side/
owner:
assignee: claude
needs:
---

# E13.h Played teams are marked per side

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
After a game each side's list marks only the team that side played.

## Context
Developer, 2026-12-02: "после сыгранного матча дизейблятся сразу 2 сборные у каждой команды. Для каждой команды должна дизеблится
только та сборная, за которую она играла". `Series` kept one mask of played teams for both sides.

## Steps
1. `Series`: a mask per side; `IsUsed(side, team)`, `SetUsed(side, team, used)`; binary form version 2 (18 bytes).
2. Team select: each list asks its own side.

## Verify
`dotnet test tests/Game.Core.Tests --filter "FullyQualifiedName~SeriesTests"`, `./scripts/Test-GodotClient.ps1` (+ `-Flow`).

## Done when
- [x] Goal works; `NOTES.md` written; `status: done`.
