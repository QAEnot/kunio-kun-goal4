---
id: E25.aa
title: "Menu keys always work (Esc = B, F1 = settings), rebind by pressing the key on its row, reset controls by mouse"
status: done
estimate: 90m
depends: E25.x
scope: godot/Scripts/Input/; godot/Scripts/Ui/; godot/Scripts/Settings/OptionsScreen.cs; godot/Scripts/Boot/SettingsOverlay.cs; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Debug/FlowPilot.cs; data/text/; docs/DECISIONS.md; tasks/E25-review-fixes/aa-menu-keys-esc/
owner:
assignee: claude
needs:
---

# E25.aa Menu keys always work, direct rebind, mouse reset

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
Developer 2026-12-16: the menus always answer to fixed keys (arrows, Enter = Start, Esc = B, Space = A) besides the game bindings, so a
broken binding cannot lock the player out. On the controls page a button is rebound by focusing its row and pressing the new key. A
reset of the controls can be clicked with the mouse.

## Context
E25.b/E25.x: `PadReader.MenuKeys` (Backspace = B); a menu key bound on pads 1-3 stays theirs even on screens they do not steer. Esc opens
the settings overlay anywhere (2026-12-09). Answers 2026-12-16: F1 opens the settings anywhere (menus and match); Esc in a match still
opens them; on a button row every key is the new binding except Up/Down arrows (move) and Esc (back); arrows come back by the reset.

## Read first
- `godot/Scripts/Input/PadReader.cs`, `godot/Scripts/Boot/SettingsOverlay.cs`, `godot/Scripts/Settings/OptionsScreen.cs`,
  `godot/Scripts/Ui/Screens/SettingsMenuScreen.cs`, `godot/Scripts/Ui/UiScreenView.cs`.

## Steps
1. `PadReader.MenuKeyMap`: B = Escape (not Backspace); a menu key bound on pads 1-3 stays theirs only while that pad steers the screen.
2. Settings overlay: F1 anywhere; Esc only outside UI screens (the match).
3. Controls page: key rows take the pressed key at once; the gamepad row takes a gamepad button; no waiting prompt.
4. Mouse on the settings screen: hover focuses a row, a click chooses it; the reset row resets the controls.
5. Smoke updated; DECISIONS line.

## Do not
- Do not change the match readers or the saved bindings' format.

## Verify
Client build and smoke (`task.py finish`).

## Done when
- [ ] Steps in, client builds, smoke passes; `NOTES.md`; committed with `E25.aa: …`.
