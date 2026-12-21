---
id: E22.v
title: Show Misako beside the settings hints
status: done
estimate: 30m
depends: E22.u
scope: src/Game.Core/Sprites/T358SpriteImage.cs; godot/Scripts/Settings/OptionsScreen.cs; godot/Scripts/Ui/Screens/SettingsMenuScreen.cs; godot/Scripts/Boot/RomPicker.cs; tests/Game.Content.Tests/FontTests.cs; tests/Game.Content.Tests/T358MisakoTests.cs; docs/DECISIONS.md; tasks/E22-screen-polish/v-misako/; artifacts/
owner:
assignee: codex
needs:
---

# E22.v Misako in settings

## Goal
Use the developer's chosen E22.u Misako preview on the settings screen.

## Context
The two hand poses need two extra T358 CHR units in the local classic pack.

## Read first
- E22.u NOTES.md, T358SpriteImage, SettingsMenuScreen, OptionsScreen and RomPicker.OptionsSmoke.

## Steps
1. Include the optional units and check both poses.
2. Display Misako with the approved palette and place her next to the hints. Keep the existing fallback for older packs.
3. Build and verify a local pack, compare it to the installed one and update the local sprite file and manifest.

## Do not
- Add extracted art to git, modify ROMs or change the music screen.

## Verify
- `python scripts/task.py test Game.Content.Tests "T358MisakoTests|FontTests"`
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1` with old and new packs.

## Done when
- [ ] Both poses and the earlier pack are checked.
- [ ] Notes and local previews are ready.
