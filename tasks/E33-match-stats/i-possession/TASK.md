---
id: E33.i
title: Name the ball carrier in quiet stretches of play
status: done
estimate: 45m
depends: E33.h
assignee: codex
owner:
needs:
scope: src/Game.Presentation/Modern/Commentary.cs; src/Game.Presentation/Modern/Hud.Commentator.cs; tests/Game.Presentation.Tests/Modern/CommentaryTests.cs; godot/Scripts/Settings/ClientText.cs; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Net/NetMatchRunner.cs; data/text/; tasks/E33-match-stats/i-possession/
---

# E33.i Possession calls

## Goal
Fill quiet play with short bilingual calls naming the current carrier, including active room nicknames.

## Context
Direct developer request. E33.d resolves network names and E33.h gives the clock and whistle their own reactions.

## Read first
- Commentary, Hud.Commentator, MatchReferee.Record, ClassicBallCarry, Teams.FromEngine, TeamChoice and HumanMarkers.

## Steps
1. Track sustained live possession on visible steps and interrupt it on events or changes of owner.
2. Resolve names from the room and the lineup and add compact RU and EN captions.
3. Test cadence, names, resets and priority in CommentaryTests.

## Do not
Change gameplay, recordings, network messages or assets.

## Verify
Run `python scripts/task.py test Game.Presentation.Tests "CommentaryTests|HudTests"`, `python scripts/task.py test Game.Content.Tests TextTests` and `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1 -Netplay -Screen classic`. All should pass.

## Done when
- [ ] Quiet play names the right carrier and gives way to events.
- [ ] Checks and observations recorded in NOTES.md.
