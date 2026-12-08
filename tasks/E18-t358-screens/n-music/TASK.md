---
id: E18.n
title: Music as T358 02/8B
status: in-progress
estimate: 60m
depends: E18.f
scope: godot/Scripts/Ui/Screens/MusicScreen.cs; godot/Scripts/Ui/Screens/MusicView.cs; tasks/E18-t358-screens/n-music/; godot/Scripts/Boot/RomPicker.cs (the music smoke)
owner: claude
assignee: claude
needs: rom
---

# E18.n Music as T358 02/8B

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The music screen matches 02/8B: the cheerleader (type 7, E18.d) at the left, right column of 8 tracks and left column Рандом/Ромхак1-5 on a 24-px step, every item white and underlined with a dotted rule, the cursor starting on Рандом.

## Context
E18.c NOTES "Music 02/8B". The track names keep the client's spelling (developer did not take T358's).

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, the section of this screen and "Common to every menu screen".
- The pair `artifacts/e18c/music.png` (top: T358, bottom: client) and the T358 TXT files in `artifacts/t358/screens/`.

## Steps
1. Layout, rules, colours.
2. Cheerleader via `MenuSprites`.
3. Initial cursor on Рандом.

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
- [ ] `status: done`, owner cleared, committed with `E18.n: …`.
