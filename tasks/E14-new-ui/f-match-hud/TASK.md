---
id: E14.f
title: Match HUD: time, half, scores, minimap, wind and weather meters, pause owner
status: todo
estimate: 60m
depends: E11.f, E13.f, E12.d
scope: src/Game.Presentation/Modern/Hud.cs; tests/Game.Presentation.Tests/HudTests.cs; godot/Scripts/Loop/MatchRunner.cs; E14-new-ui/f-match-hud/
owner:
assignee: claude
needs: rom
---

# E14.f Match HUD: time, half, scores, minimap, wind and weather meters, pause owner

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The bottom panel of the modern view (`gbCl9D9pjH`):
- **left:** time with the half number (1, 2; 3, 4 in overtime), the current match score and the series score;
  "Pause" + who paused while paused, then the 5 s countdown;
- **centre:** a minimap with the human players' numbers, dots for bots and the ball;
- **right:** wind direction and the current weather meters (wind, humidity, rain, storm, tornado).
The original status bar is not drawn.

## Context
Inputs from Core RAM and the flow state (E13), documented in E12.d. Drawn by the presentation (engine-free), shown by the client.

## Read first
- `research/notes/T358-MATCH.md`; `ModernView` (E11.d).

## Steps
1. `Hud.Render(ram, flow, Span<byte> indices)` into the reserved strip; minimap scale from E12.d.
2. Tests on recorded states: numbers, dots, meters; pause label and countdown.

## Do not
- Do not cover the field area.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes.

## Done when
- [ ] HUD matches the screenshot layout; tests pass.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E14.f: …`.
