---
id: E36.b
title: Add gifts, equipment, player profiles and meeting calls
status: done
estimate: 60m
depends: E36.a
scope: tasks/E36-career/b-items/; src/Game.Core/; tests/Game.Core.Tests/; godot/Scripts/; godot/Scenes/Ui/; data/text/
owner:
assignee: codex
needs:
---

# E36.b Add gifts, equipment, player profiles and meeting calls

## Goal
Add gifts, equipment, player profiles and meeting calls. Requested by developer on 2026-12-20.

## Context
Extend the offline classic campaign in E36.a with the local pack.

## Read first
E36.a NOTES, ClassicCareer, ClassicMenuScreen0D, ClassicTeamStats, ClassicMatchFlow, CareerScreen and CareerView.

## Steps
1. Share $0D logic for item access, preference, flags and phone replies.
2. Persist condition flags by player and test their lifetime, including substitutions.
3. Add localized profiles, gifts, calls and a client smoke path.

## Do not
Keep network and New Challenge separate. No assets, ROM changes or distribution.

## Verify
Run Game.Core.Tests filtered on ClassicCareer and affected menus, Game.Content.Tests TextTests|FontTests, then scripts/Test-GodotClient.ps1.

## Done when
- [x] Reachable from the career, covered by tests, localized and documented.

