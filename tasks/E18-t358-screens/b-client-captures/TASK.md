---
id: E18.b
title: Client screenshots of every non-game screen (smoke switch)
status: done
estimate: 60m
depends: 
scope: godot/Scripts/Boot/; godot/Scripts/Debug/FlowPilot.cs; scripts/Test-GodotClient.ps1; tasks/E18-t358-screens/b-client-captures/
owner:
assignee: claude
needs: rom
---

# E18.b Client screenshots of every non-game screen (smoke switch)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A headless smoke `--smoke-shots <dir>` walks the client's menus (the E14 screens in `godot/Scripts/Ui/Screens/`) and
saves the native-resolution picture of each screen and sub-state as PNG, so E18.c can put them next to the T358
captures of E18.a.

## Context
E18 (`GROUP.md`). The screens: main menu, team select, match settings, weather, versus/presentation, locker room,
tactics, forecast, music, results (and the penalty screens if they are separate). The smokes are parsed in
`RomPicker.cs` and `KunioSession.cs` (`--smoke-flow`, `--smoke-screen`, ...); `scripts/Test-GodotClient.ps1` runs them.

## Read first
- `godot/Scripts/Boot/RomPicker.cs` (smoke switches near line 820-880), `KunioSession.cs`.
- `godot/Scripts/Ui/UiCanvas.cs`, `UiScreen.cs`, `UiScreenView.cs` (how a screen is drawn and at what size).
- `scripts/Test-GodotClient.ps1`.

## Steps
1. Add `--smoke-shots <dir>`: drive the menus by synthetic pad input through the same states the E18.a script
   visits; save each screen's canvas (not the scaled window) as `<screen>-<state>.png`.
2. Add `-Shots <dir>` to `Test-GodotClient.ps1`.
3. List in `NOTES.md` the files and the screens covered; screens that cannot be reached headless, with the reason.

## Do not
- Do not change the screens themselves (that is E18.c's leaves).
- Do not write the PNGs into the repository: use `artifacts/`.

## Verify
`./scripts/Test-GodotClient.ps1 -Shots artifacts/client/screens` (short run): one PNG per screen, opened by eye.

## Done when
- [ ] Every client non-game screen saved, or listed with the reason.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E18.b: …`.
