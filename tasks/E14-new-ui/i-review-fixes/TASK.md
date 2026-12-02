---
id: E14.i
title: Developer review fixes: minimap readability, A moves on, no double Start
status: done
estimate: 45m
depends: E14.e, E14.f
scope: src/Game.Presentation/Modern/Hud.cs; tests/Game.Presentation.Tests/Modern/HudTests.cs; godot/Scripts/Ui/; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Input/PadReader.cs; godot/Scripts/Loop/MatchRunner.cs; E14-new-ui/i-review-fixes/
owner:
assignee: claude
needs: 
---

# E14.i Developer review fixes: minimap readability, A moves on, no double Start

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The developer's review of E14.a-E14.f (2026-12-02):

Minimap:
- the ball a little larger;
- the field markings clearly visible;
- the colours a little dimmer;
- the mark of a human's own player a little larger than the other players'.

Menus:
- A moves to the next setting of the screen; on the last one it goes to the next screen;
- Start skips screens (the weather screen especially): a press is counted twice.

## Steps
1. Minimap: dim the field, keep the lines bright, larger ball and human marks; tests.
2. Menus: a screen ignores buttons already held when it opens; A advances (toggles flip with left/right only, the own half time keeps its editor).
3. Smokes updated; full tests.
