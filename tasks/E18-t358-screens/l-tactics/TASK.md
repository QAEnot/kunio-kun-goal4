---
id: E18.l
title: Tactics as T358 02/87 (faces on the board, substitutes box)
status: in-progress
estimate: 60m
depends: E18.f
scope: godot/Scripts/Ui/Screens/TacticsScreen.cs; godot/Scripts/Ui/Screens/TacticsView.cs; tasks/E18-t358-screens/l-tactics/; src/Game.Content/Packs/T358Font.cs (squares, markers, the card face); godot/Scripts/Ui/UiCanvas.cs, godot/Scripts/Ui/UiScreenView.cs (card colours)
owner: claude
assignee: claude
needs: rom
---

# E18.l Tactics as T358 02/87 (faces on the board, substitutes box)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The tactics screen matches 02/87 page 1: faces of the players on the board with GK/DF/MF/FW labels and the captain mark, white formations, the substitutes box with inverse number squares, white and blue stats and coloured state icons. The plan stays on this page (developer).

## Context
E18.c NOTES "Tactics 02/87". Developer, 2026-12-07: the plan stays where it is. Faces: locate the record of 02/87 in `locker-09-0287-row0.txt` (heads of the team's characters).

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, the section of this screen and "Common to every menu screen".
- The pair `artifacts/e18c/tactics.png` (top: T358, bottom: client) and the T358 TXT files in `artifacts/t358/screens/`.

## Steps
1. Find the face frames (TXT objects); draw them via `MenuSprites` (add a head call to `T358SpriteImage` only if needed, then split it off to the sprites scope).
2. Labels GK/DF/MF/FW; captain mark.
3. Substitutes box: number squares, stat colours, icon colours.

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
- [ ] `status: done`, owner cleared, committed with `E18.l: …`.
