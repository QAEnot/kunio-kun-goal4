---
id: E14.m
title: The original's versus animation between the weather and the half settings
status: done
estimate: 60m
depends: E14.l
scope: godot/Scripts/Ui/Screens/; godot/Scripts/Loop/; godot/Scenes/Ui/; godot/Scripts/Boot/RomPicker.cs; src/Game.Core/Flow/MatchStarter.cs; tests/Game.Core.Tests/Flow/; E14-new-ui/m-versus-screen/
owner:
assignee: claude
needs: rom
---

# E14.m The original's versus animation between the weather and the half settings

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer, 2026-12-02: after the weather screen the match must not start at once: first the original's animation after the team choice
(the versus screen: both emblems, one team walks to the other), then the half settings (E14.h), then the match.

## Context
- The screen is the original's 02/03, ported literally as `ClassicMenuScreen3` (setup from `$052C`/`$052D` and `$0529`; Start or a
  countdown ends it; `$59` = 4 when its fade-out is done). Our power-on route shows it: `artifacts/screens/original/default-13-screen-02-03.png`.
- `MatchStarter` builds the match's first state; the versus screen can run on a copy of it with `$58` = 2, `$59` = 3, `$05C9` = 0.

## Steps
1. A Core entry that prepares the versus screen for a `MatchConfig` (teams, `$0529`) and says when it is over; tests (it reaches `$59` = 4,
   both teams' figures set, Start ends it early).
2. Client: the weather's Start shows it (PpuFrameSource, console frame, 4:3 in the 16:9 window), then the half settings, then the match from
   `MatchStarter`'s state.
3. Smoke with synthetic input.
