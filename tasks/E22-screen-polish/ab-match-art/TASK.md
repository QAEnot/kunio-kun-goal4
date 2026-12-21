---
id: E22.ab
title: Use pack artwork on career stadium screens and match previews
status: done
estimate: 40m
depends: E33.g, E36.d
scope: tasks/E22-screen-polish/ab-match-art/; src/Game.Presentation/Modern/T358Players.cs; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Video/PpuFrameSource.cs; godot/Scripts/Ui/Screens/CareerView.cs; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/TeamEditor/StadiumEditor.Objects.cs; tests/Game.Presentation.Tests/StartScreenshots.cs; tests/Game.Presentation.Tests/Modern/HudTests.cs; tests/Game.Presentation.Tests/Modern/CommentaryTests.cs
owner:
assignee: codex
needs:
---

# E22.ab Match artwork

## Goal
Fix the missing career stadium graphics and the outdated match screenshots reported by the developer.

## Context
E33.g diagnostic pictures came from several renderers. The weather smoke omitted both player art and the local HUD. Career loaded players but omitted stadium art.

## Read first
E22.c, E36.d and E33.g NOTES. MatchRunner.OpenMatch, CareerView.Smoke, RomPicker.WeatherSmoke, ClassicPresentation and the match picture tests.

## Steps
1. Reuse pack players with the default kits and connect stadium art in career.
2. Update the weather, HUD, commentary and stadium match pictures. Preserve extended RGB colours.
3. Check rendered frames including the half-time screen and local match flow.

## Do not
Keep gameplay, localization choices, pack data and console reference tests unchanged.

## Verify
Run `python scripts/task.py test Game.Presentation.Tests "HudTests|CommentaryTests|T358StadiumTests"` and `powershell -File scripts/Test-GodotClient.ps1 -Flow -Screen wide` with local screenshots. All must pass.

## Done when
- [ ] The classic pack renders the current players, stadium and localized HUD in the affected paths. Tests and observations are recorded.
