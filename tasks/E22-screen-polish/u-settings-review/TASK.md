---
id: E22.u
title: Simplify settings and explain scaling, pixels and tap buffering
status: done
estimate: 55m
depends: E38.a
scope: godot/Scripts/; data/text/; src/Game.Presentation/Modern/Hud.cs; tests/Game.Presentation.Tests/Modern/HudTests.cs; tests/Game.Content.Tests/FontTests.cs; docs/REFEREE.ru.md; docs/emu-land/guide.bbcode.txt; docs/DECISIONS.md; tasks/E22-screen-polish/u-settings-review/; artifacts/
owner:
assignee: codex
needs:
---

# E22.u Settings review

## Goal
Simplify the settings screen and add local control of HUD commentary.

## Context
The developer requested the settings revision on 2026-12-21 and asked about unused sprite art.

## Read first
- SettingsMenuScreen, ClientSettings, SettingsStore, VideoApplier, PadReader, ClientText, Hud, RomPicker.
- E18.d notes and E22 GROUP.md.

## Steps
1. Put the format before window size, explain scaling, pixel shape and tap buffering in both languages.
2. Remove the render cap, sprite limit and referee controls. Enable reporting and show all sprites by default.
3. Add a saved, default-on commentator toggle and check the settings and HUD paths.
4. Review the available menu sprites and record evidence.

## Do not
- Change the simulation, network protocol or original ROM. Keep all extracted art out of git.

## Verify
- `python scripts/task.py test Game.Presentation.Tests "HudTests|CommentaryTests|SpriteLimitTests"`
- `python scripts/task.py test Game.Content.Tests "FontTests|TextTests"`
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1`
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1 -Netplay`

## Done when
- [ ] Menu, defaults and commentary are verified.
- [ ] Findings and test results recorded in NOTES.md.
