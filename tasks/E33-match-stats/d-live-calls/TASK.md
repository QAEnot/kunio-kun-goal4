---
id: E33.d
title: Verify restart pictures and add expressive calls with network player names
status: done
estimate: 60m
depends: E33.c
assignee: codex
owner:
needs:
scope: src/Game.Presentation/Modern/; tests/Game.Presentation.Tests/Modern/; godot/Scripts/Net/NetMatchRunner.cs; godot/Scripts/Video/PpuFrameSource.cs; data/text/; tasks/E33-match-stats/d-live-calls/
---

# E33.d Live calls

## Goal
Review free kicks and penalties, animate the booth and identify human actors by their current network names.

## Context
Developer follow-up to E33.c. The referee classifies fouls by position. The restart itself is a separate observation.

## Read first
- Commentary, Hud, NetMatchRunner, HumanMarkers, ClassicKickoffSetup and Penalties.

## Steps
1. Exercise both restarts in the match renderer.
2. Extend expressions and bilingual reactions, with compact text fitting.
3. Map human inputs to the current lobby roster and test AI and shootout handling.

## Do not
Change simulation, networking or the report format. Keep screenshots local.

## Verify
Run python scripts/task.py test Game.Presentation.Tests "HudTests|CommentaryTests" and python scripts/task.py test Game.Content.Tests TextTests. Run the Godot network smoke.

## Done when
- [ ] Both views inspected, tests green and results recorded in NOTES.md.
