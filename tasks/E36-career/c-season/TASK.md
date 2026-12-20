---
id: E36.c
title: Finish the offline classic season from setup through the cup and endings
status: done
estimate: 60m
depends: E36.b
scope: tasks/E36-career/c-season/; src/Game.Core/; tests/Game.Core.Tests/; godot/Scripts/; godot/Scenes/Ui/; data/text/
owner:
assignee: codex
needs:
---

# E36.c Finish the offline classic season from setup through the cup and endings

## Goal
Finish the offline classic season from setup through the cup and endings. Requested by developer on 2026-12-20.

## Context
Extend the offline classic campaign in E36.a with the local pack.

## Read first
E36.a NOTES, ClassicCareer, ClassicMenuScreen0D, ClassicTeamStats, ClassicMatchFlow, CareerScreen and CareerView.

## Steps
1. Complete season setup, locker room forecast, in-game music and results history.
2. Present the actual cup draw, records and endings. Verify continue and restart.
3. Run a full accelerated client campaign with the classic content pack.

## Do not
Keep network and New Challenge separate. No assets, ROM changes or distribution.

## Verify
Run Game.Core.Tests filtered on ClassicCareer and affected menus, Game.Content.Tests TextTests|FontTests, then scripts/Test-GodotClient.ps1.

## Done when
- [x] Reachable from the career, covered by tests, localized and documented.

