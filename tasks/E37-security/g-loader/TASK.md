---
id: E37.g
title: Animate connection waits and version checks in the game UI
status: done
estimate: 55m
depends: E37.f, E37.g.1
scope: godot/Scripts/Ui/BusyPanel.cs; godot/Scripts/Ui/BusyPanel.cs.uid; godot/Scripts/Ui/UiScreenView.cs; godot/Scripts/Net/LobbyScreen.cs; godot/Scripts/Net/UpdateFlow.cs; godot/Scripts/Net/NetSmoke.cs; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Boot/VersionLauncher.cs; godot/Scripts/Settings/OptionsScreen.cs; data/text/en.json; data/text/ru.json; tasks/E37-security/g-loader/
owner:
assignee: codex
needs:
---

# E37.g Animate connection waits and version checks in the game UI

## Goal
Show feedback during the waits introduced by E37. Keep the network ticking and the room exit accessible.

## Context
The developer asks for a game-style loader over a dimmed interface. Scene transitions and downloads already have their own animations.

## Read first
- `godot/Scripts/Net/LobbyScreen.cs`, `godot/Scripts/Video/SceneTransition.cs`, `godot/Scripts/Boot/VersionLauncher.cs`.
- `godot/Scripts/Ui/UiScreenView.cs` and `src/Game.Presentation/Modern/WaitingLayout.cs`.

## Steps
1. Reuse the spinning match ball, font and menu colours on a dimmed background with English and Russian labels.
2. Cover the handshake, rejoin and wait for room state. Preserve existing update and match screens.
3. Keep the UI drawing during pre-launch file checks. Exercise the overlay and capture a smoke picture.

## Do not
Do not change transport timing, trust policy, game mechanics or assets.

## Verify
```
python scripts/tasks.py --check
python scripts/task.py test Game.Content.Tests TextTests
python scripts/task.py test Game.Presentation.Tests WaitingScreenTests
scripts/Test-GodotClient.ps1 -Netplay -Shots E:/kunio-kun/artifacts/e37g-loader
scripts/Test-UpdateRelease.ps1 -Work E:/kunio-kun/artifacts/e37g-release -Port 17793
```

## Done when
- [ ] Connecting, reconnecting and checks give animated feedback without adding a wait.
- [ ] The user can leave a pending connection. The loader clears on completion.
- [ ] Tests pass and results are in NOTES.md.
