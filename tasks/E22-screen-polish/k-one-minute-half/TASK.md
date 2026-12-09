---
id: E22.k
title: Half time of 1 minute (choices 1, 2, 3, 4; default 2)
status: done
estimate: 45m
depends: E22.i
scope: src/Game.Core/Flow/; tests/Game.Core.Tests/; godot/Scripts/Ui/Screens/MatchSettingsScreen.cs; godot/Scripts/Ui/Screens/MatchSettingsView.cs; tasks/E22-screen-polish/k-one-minute-half/; godot/Scripts/Ui/Screens/RoomSettingsScreen.cs; godot/Scripts/Boot/RomPicker.cs
owner:
assignee: claude
needs: 
---

# E22.k Half time of 1 minute (choices 1, 2, 3, 4; default 2)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
The half-time screen offers 1 minute besides 2, 3 and 4 and the custom value; the default stays 2 minutes.

## Context
Core allows 120-600 s (`MatchConfig.MinHalfSeconds`, `MatchRules`); the screen's fixed choices are 2, 3, 4.

## Read first
- `src/Game.Core/Flow/MatchConfig.cs`, `MatchRules.cs` (how the half length reaches the clock in RAM).

## Steps
1. Check that the match clock takes 60 s (RAM encoding, evidence in NOTES); lower the minimum to 60.
2. Fixed choices 1, 2, 3, 4 with 2 selected by default.
3. Tests: a 60 s half ends after 60 s of match time.

## Do not
- Do not edit files outside `scope:`.
- Do not change other defaults.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: Core tests of the clock and config pass; the client smoke passes.

## Done when
- [ ] 1 minute can be chosen; the default is 2.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.k: …`.
