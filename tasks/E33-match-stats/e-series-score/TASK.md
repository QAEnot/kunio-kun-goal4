---
id: E33.e
title: Show series wins alongside the game score in match HUDs
status: done
estimate: 30m
depends: E33.d
assignee: codex
owner:
needs:
scope: godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Net/NetMatchRunner.cs; src/Game.Presentation/Modern/Hud.cs; tests/Game.Presentation.Tests/Modern/; tasks/E33-match-stats/e-series-score/
---

# E33.e Series score

## Goal
Verify the missing series line reported after the E33.d pictures. Show the series wins in score order for scored matches.

## Context
The live room start holds a series snapshot. The restart examples omitted the series.

## Read first
- Hud.Clock, MatchRunner.Finish, NetMatchRunner, Start, TeamSelectScreen, ResultsView.

## Steps
1. Use one mapping for the network and offline match.
2. Verify both views and host teams, including penalty mode and training.
3. Capture the restart examples with a nonzero series.

## Do not
Change game rules, protocol, or commit captures.

## Verify
Run python scripts/task.py test Game.Presentation.Tests "HudTests|CommentaryTests" and Godot netplay smoke.

## Done when
- [x] Tests pass and observations are in NOTES.md.
