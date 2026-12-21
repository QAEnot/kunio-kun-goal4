---
id: E22.ac
title: Check goal coverage and match announcements in the HUD
status: done
estimate: 55m
depends: E22.ab, E33.g
scope: tasks/E22-screen-polish/ac-match-banners/; src/Game.Presentation/Modern/; tests/Game.Presentation.Tests/Modern/; godot/Scripts/Boot/KunioSession.cs
owner:
assignee: codex
needs:
---

# E22.ac Match banners

## Goal
Investigate apparently missing goal banners and show all six announcements over the map as requested.

## Context
The developer noticed that some goals seem to leave the minimap visible.

## Read first
E22.c, E22.ab, E33.c and E33.g notes. ClassicFieldEvents, ClassicStatusBar, StadiumArt, Hud and ModernView.

## Steps
1. Trace the status messages and the goal animation through a match.
2. Fix display gaps and check each layout and message.
3. Record evidence and local screenshots.

## Do not
Keep gameplay, console reference output and content packs unchanged.

## Verify
Run `python scripts/task.py test Game.Presentation.Tests "HudTests|CommentaryTests|T358StadiumTests|MatchBannerTests"` and the client smoke. Expect no failures.

## Done when
- [x] Goal coverage and the other messages have been checked and documented.
