---
id: E18.q
title: Intro screens as T358 01/01 and 01/03
status: in-progress
estimate: 60m
depends: E18.p
scope: src/Game.Content/Packs/T358Intro.cs; tests/Game.Content.Tests/; godot/Scripts/Ui/Screens/IntroScreen.cs; godot/Scripts/Ui/Screens/IntroView.cs; godot/Scripts/Boot/RomPicker.cs; tasks/E18-t358-screens/q-intro/; src/Game.Content/Packs/ClassicPackBuilder.cs; src/Game.Content/Packs/ContentPack.cs; src/Game.Content/Packs/PackManifest.cs; docs/CONTENT_PACKS.md; src/Game.Core/Sprites/T358SpriteImage.cs; research/notes/T358-SPRITES.md; godot/Scripts/Ui/UiScreenView.cs; godot/Scripts/Ui/Screens/TitleView.cs; godot/Scripts/Ui/Screens/TitleScreen.cs; godot/Scenes/; godot/Scripts/Debug/FlowPilot.cs; tests/Nes.Oracle.Tests/
owner: claude
assignee: claude
needs: rom, user
---

# E18.q Intro screens as T358 01/01 and 01/03

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Before the title the client shows the hack's 01/01 logo fade and the 01/03 story page (text between two rules, the monk), as the hack does; any button skips.

## Context
Developer, 2026-12-07: all three intro screens. Ask the developer whether the story text changes between runs (the capture has one).

## Read first
- E18.c NOTES "Title and intro"; `menus-00-0101-logo`, `menus-01-0103-title` captures.

## Steps
1. Read the story text from the hack (pack, never committed) or ask how it is chosen.
2. Monk via E18.e.
3. Screens and boot flow; timings from the hack.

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
- [ ] `status: done`, owner cleared, committed with `E18.q: …`.
