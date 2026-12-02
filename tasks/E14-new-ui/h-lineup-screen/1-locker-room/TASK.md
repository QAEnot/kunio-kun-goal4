---
id: E14.h.1
title: Locker room menu before the half (T358 02/84) and its captain flow
status: todo
estimate: 60m
depends: E14.m
scope: godot/Scripts/Ui/Screens/; godot/Scenes/Ui/; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Boot/RomPicker.cs; data/text/; E14-new-ui/h-lineup-screen/1-locker-room/
owner:
assignee: claude
needs: rom
---

# E14.h.1 Locker room menu before the half (T358 02/84) and its captain flow

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
After the versus screen (E14.m) the locker room menu as in T358, then the match. T358's screen (decoded, `../NOTES.md`):
"⚽ Раздевалка", "1й тайм", the tactics board picture, a box with two columns: Тактика, Игроки, В игру | Погода, Информация,
Характ—ки, Музыка. It is the original's 02/04 restyled: the same cursor (05:90EE) and selection table (05:92BF).

## Rules (05:92BF for family $40, confirmed on T358 runs)
- Тактика -> the tactics screen (E14.h.2); Погода -> 02/08 (E14.h.4); Музыка -> 02/0B (E14.h.5); Игроки, Информация, Характ—ки disabled.
- В игру (or Start): team 1's captain is done, the menu passes to team 2's captain (`$05CC` = 1); when team 2 is done the half starts.
  A computer team is skipped.
- Until E14.h.4/5 Погода and Музыка are shown disabled.

## Steps
1. Screen with the UI kit, strings in data/text; owner = the current team's captain's pad.
2. Client flow: versus -> locker room (team 1, then team 2) -> match.
3. Smoke with synthetic input.
