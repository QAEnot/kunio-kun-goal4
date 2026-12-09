---
id: E20.i
title: Team select: after the team, choose the field player's and the keeper's kit (Left/Right shirt, Up/Down shorts)
status: done
estimate: 60m
depends: E20.h
scope: godot/Scripts/Ui/Screens/TeamSelectScreen.cs; godot/Scripts/Ui/Screens/TeamSelectView.cs; godot/Scripts/Ui/MenuSprites.cs; godot/Scripts/Ui/UiCanvas.cs; godot/Scripts/Debug/FlowPilot.cs; godot/Scripts/Boot/RomPicker.cs; data/text/; tasks/E20-kit-colours/i-team-select-kits/
owner:
assignee: claude
needs: rom
---

# E20.i Team select: after the team, choose the kit of the field player and the keeper

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
On team select, A on a team moves the side's cursor to its field player (the figure under the list): Left/Right
change the shirt, Up/Down the shorts, live on the figure; A moves to the keeper, the same; A again: the side is
picked. B steps back one stage. A warning line shows while the two sides' kits clash. An AI side gets a random
non-clashing kit (E20.h). Picks are saved per team.

## Context
Developer, 2026-12-09 (docs/DECISIONS.md). Today A picks the team (`Series.SetPick`), Left/Right of pad 0 switch the
tabs; the players under the lists draw `T358SpriteImage.MenuKits` (`Players`). Player 1 chooses for a CPU team 2:
the CPU side skips the kit stage (random kit).

## Read first
- `godot/Scripts/Ui/Screens/TeamSelectScreen.cs` (`Handle`, `Players`), E20.h NOTES.

## Steps
1. Per side a stage: team → field kit → keeper kit → picked; the marker on the figure being edited.
2. Left/Right / Up/Down step the shirt / shorts nibble with a wrap (tabs switch only outside the kit stage).
3. The figures draw the side's pick (`UiObject.Kit`); a clash line (RU/EN) under the score.
4. Done (both picked) keeps the picks for the match (E20.h) and saves them.
5. FlowPilot/smoke: the flow still reaches the match; a scripted kit change is logged.

## Do not
- Do not edit files outside `scope:`.

## Verify
```
./scripts/Test-GodotClient.ps1 -Flow
```

## Done when
- [x] The kit is chosen on team select as described, shown live, saved, and a clash is shown.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E20.i: …`.
