---
id: E33.h
title: Animate the commentator at the end of each half and react to close finishes
status: done
estimate: 55m
depends: E33.d, E22.ac
scope: src/Game.Presentation/Modern/Commentary.cs; src/Game.Presentation/Modern/Hud.Commentator.cs; src/Game.Presentation/Modern/Hud.Studio.cs; godot/Scripts/Video/PpuFrameSource.cs; data/text/ru.json; data/text/en.json; tests/Game.Presentation.Tests/Modern/CommentaryTests.cs; tasks/E33-match-stats/h-emotions/
owner:
assignee: codex
needs:
---

# E33.h Commentary

## Goal
Build tension in late play, take a tea break between halves and react physically to the result.

## Context
Direct developer request. E33.d supplies local portraits and captions. E22.ac distinguishes field messages.

## Read first
E33.d and E22.ac NOTES, Commentary, Hud, ClassicMatchClock, ClassicFieldEvents, ClassicMatchStep, MatchRules, Penalties and PpuFrameSource.

## Steps
1. Select calls and expressions by clock, score, facts and whistle.
2. Animate the studio in both layouts and add RU and EN captions.
3. Test event priorities, transitions and pixels in CommentaryTests.

## Do not
Change gameplay or commit private art or captures.

## Verify
Run `python scripts/task.py test Game.Presentation.Tests "CommentaryTests|HudTests|MatchBannerTests|ModernViewTests"`, `python scripts/task.py test Game.Content.Tests TextTests` and `powershell -File scripts/Test-GodotClient.ps1`. All must pass.

## Done when
- [ ] Reactions follow the match, stay inside the panel and have reviewed examples.
- [ ] Tests pass and NOTES.md records the evidence and limitations.
