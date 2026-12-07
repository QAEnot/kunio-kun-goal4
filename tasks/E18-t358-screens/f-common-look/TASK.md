---
id: E18.f
title: Common look of the menus: T358 background, sprite layer, marker cursor
status: in-progress
estimate: 60m
depends: E18.d
scope: godot/Scripts/Ui/UiCanvas.cs; godot/Scripts/Ui/UiElements.cs; godot/Scripts/Ui/UiScreen.cs; godot/Scripts/Ui/UiScreenView.cs; godot/Scripts/Ui/MenuSprites.cs; tasks/E18-t358-screens/f-common-look/
owner: claude
assignee: claude
needs: rom
---

# E18.f Common look of the menus: T358 background, sprite layer, marker cursor

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Every UI screen has T358's navy background RGB (24, 60, 92), can draw hack objects (E18.d) over its text, shows the cursor as the marker "1"/"2" instead of ▶ and the dotted underline, and drops the START hints.

## Context
E18.c "Common to every menu screen". Developer, 2026-12-07: remove the START hints. The screen leaves E18.g-E18.p rely on this. Results (no T358 screen) gets only this look.

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, the section of this screen and "Common to every menu screen".
- The pair `artifacts/e18c/mainmenu.png` (top: T358, bottom: client) and the T358 TXT files in `artifacts/t358/screens/`.
- `godot/Scripts/Ui/VersusArt.cs` (RGB drawing of hack graphics).

## Steps
1. UiCanvas: a colour outside the NES palette for the background (the canvas stays palette-indexed; map one spare index to the RGB value in `UiScreenView`).
2. `MenuSprites`: draws a `T358SpriteImage` object at a canvas position on top of the canvas (RGB layer of the view); falls back to the old ▶ without the pack.
3. Cursor: the focused element draws the marker of the side whose input it reads, left of the value; remove the underline.
4. Remove the START hint labels from every screen that has them (one line each; the screens' own leaves do the rest).
5. Keep the 240 → 224 rule: client y = T358 y − 8.

## Do not
- Do not edit files outside `scope:`.
- Do not commit anything read from a ROM (E8 rule): hack graphics and texts come from the local pack.

## Verify
```
. ./scripts/Use-Godot.ps1; dotnet build godot/Kunio.Client.csproj
./scripts/Test-GodotClient.ps1 -Shots artifacts/client/screens
```
Then compare the new `flow-*` shot of the screen with the T358 capture (or rebuild the pair in `artifacts/e18c/`, E18.c NOTES).
Expected: flow ok; the screen's shot matches the E18.c table (positions within 1-2 px).

## Done when
- [ ] Goal works; `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E18.f: …`.
