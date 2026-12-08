---
id: E18.o
title: Presentation screen as T358 02/83
status: done
estimate: 60m
depends: E18.e, E18.f
scope: godot/Scripts/Ui/VersusArt.cs; godot/Scripts/Loop/MatchRunner.cs; tasks/E18-t358-screens/o-presentation/; godot/Scripts/Ui/MenuSprites.cs; data/text/ru.json; data/text/en.json; research/notes/T358-SPRITES.md; godot/Scripts/Boot/RomPicker.cs
owner:
assignee: claude
needs: rom
---

# E18.o Presentation screen as T358 02/83

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The versus screen is the hack's: navy background, the header in two lines, emblem boxes at x 32 and 160 with shadows, the hack's VS logo, names without the variant digit, flags with shadows, the ship crossing.

## Context
E18.c NOTES "Presentation 02/83". Today the client draws the original's screen with the hack's emblems on top (E14.q).

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, the section of this screen and "Common to every menu screen".
- The pair `artifacts/e18c/versus.png` (top: T358, bottom: client) and the T358 TXT files in `artifacts/t358/screens/`.
- `godot/Scripts/Ui/VersusArt.cs`, `MatchRunner.cs` around `_versusArt`.

## Steps
1. Draw the whole screen from the hack data (E18.e) instead of over the original's frame; keep the original's timing.
2. Header text in `Strings` (the stage name).
3. Ship path from the captures (x per frame).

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
- [x] `status: done`, owner cleared, committed with `E18.o: …`.
