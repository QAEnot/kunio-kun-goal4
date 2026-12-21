---
id: E25.ag
title: Correct online penalties, field numbers and team previews between games
status: done
estimate: 60m
depends: E25.af
scope: godot/Scripts/Net/LobbyScreen.cs; godot/Scripts/Net/NetLockerView.cs; godot/Scripts/Net/NetTeamSelectView.cs; godot/Scripts/Net/NetWaiting.cs; godot/Scripts/Ui/Screens/LockerRoomScreen.cs; src/Game.Core/ClassicFieldEvents.cs; src/Game.Core/ClassicKickoffSetup.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicPlayerContact.cs; src/Game.Core/Flow/MatchRules.cs; src/Game.Core/MatchFact.cs; src/Game.Core/SimulationVersion.cs; src/Game.Net/Messages/LobbyMessages.cs; src/Game.Presentation/ClassicPresentation.cs; src/Game.Presentation/Modern/FieldNumbers.cs; src/Game.Presentation/Modern/Hud.Banners.cs; src/Game.Presentation/Modern/Hud.Commentator.cs; src/Game.Presentation/Modern/ModernView.cs; tests/Game.Core.Tests/SimulationVersionTests.cs; tests/Game.Net.Tests/Lobby/LobbyTests.cs; tests/Game.Presentation.Tests/Modern/CommentaryTests.cs; tests/Game.Presentation.Tests/Modern/FieldNumbersTests.cs; tests/Game.Presentation.Tests/Modern/MatchBannerTests.cs; tests/Game.Core.Tests/PenaltyRestartTests.cs; tasks/E25-review-fixes/ag-net-restarts/
assignee: codex
owner:
needs:
---

# E25.ag Online match review

## Goal
Give a penalty without a wall for online fouls in the box. Reduce player numbers and verify team identity across matches.

## Context
Developer report of 2026-12-21. The referee distinguishes fouls by position, but the restart uses only the vertical band.

## Read first
- src/Game.Core/ClassicPlayerContact.cs, MatchFact.cs, ClassicKickoffSetup.cs and Flow/Penalties.cs
- src/Game.Presentation/Modern/FieldNumbers.cs and godot/Scripts/Net/NetLockerView.cs
- src/Game.Net/Lobby/Lobby.cs and godot/Scripts/Net/NetWaiting.cs

## Steps
1. Use the existing area check and spot coordinates. Cover both ends, regular free kicks and the return to play.
2. Keep the outlined network markers centred at a smaller size.
3. Check swapped teams and fresh selections from the lobby through the locker. Correct stale figures.

## Do not
Do not change classic play, shootouts or the original ROM.

## Verify
```
python scripts/task.py test Game.Core.Tests "RefereeFact|PenaltyRestart|ClassicPlayerContact|SimulationVersion|Penalties|Kickoff|ClassicFieldEvents"
python scripts/task.py test Game.Presentation.Tests "FieldNumbers|MatchBanner|Commentary"
python scripts/task.py test Game.Net.Tests "LobbyTests|ClassicNetMatch"
```
All pass. Run the Godot smoke at finish.

## Done when
- [ ] Network rules, numbers and rematch identity verified.
- [ ] NOTES.md records evidence, tests and limitations.
