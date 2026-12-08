---
id: E18.p
title: Title screen as T358 01/0A
status: done
estimate: 60m
depends: E18.e, E18.f, E18.k
scope: src/Game.Content/Packs/T358Title.cs; tests/Game.Content.Tests/; godot/Scripts/Ui/Screens/TitleScreen.cs; godot/Scripts/Ui/Screens/TitleView.cs; godot/Scripts/Ui/UiCanvas.cs; godot/Scripts/Ui/UiScreenView.cs; godot/Scenes/; godot/Scripts/Boot/RomPicker.cs; tasks/E18-t358-screens/p-title/; src/Game.Content/Packs/ClassicPackBuilder.cs; src/Game.Content/Packs/ContentPack.cs; docs/CONTENT_PACKS.md; godot/Scripts/Boot/KunioSession.cs; godot/Scripts/Debug/FlowPilot.cs; tests/Nes.Oracle.Tests/; src/Game.Content/Packs/PackManifest.cs
owner:
assignee: claude
needs: rom
---

# E18.p Title screen as T358 01/0A

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The client opens on the hack's title (01/0A): logo, credits, ball, "Нажмите Старт!", © 1993 TECHNOS; Start goes to the main menu.

## Context
Developer, 2026-12-07: all three intro screens. The logo and credits are background tiles of the hack: a new pack asset (bg CHR + nametable + palette of 01/0A) built from the developer's ROM, never committed.

## Read first
- E18.c NOTES "Title and intro"; `artifacts/t358/screens/menus/menus-02-010A-next.{png,txt}` (bg cells, palette).
- `src/Game.Content/Packs/T358Sprites.cs` (how a hack asset enters the pack), `docs/CONTENT_PACKS.md`.

## Steps
1. Find the nametable source of 01/0A (TXT bg cells, the hack's screen loader).
2. Pack asset and its builder; test against the capture.
3. Title screen in the client; boot flow: title → main menu.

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
- [x] Goal works; `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E18.p: …`.
