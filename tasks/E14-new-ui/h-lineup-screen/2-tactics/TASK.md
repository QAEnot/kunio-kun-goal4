---
id: E14.h.2
title: Tactics screen (T358 02/87): formation and substitutions with player cards
status: done
estimate: 60m
depends: E14.h.1, E14.h.3
scope: godot/Scripts/Ui/Screens/; godot/Scenes/Ui/; godot/Scripts/Boot/RomPicker.cs; src/Game.Core/Flow/PlayerCards.cs; tests/Game.Core.Tests/Flow/; data/text/; data/font/extra.json; tests/Game.Content.Tests/FontTests.cs; E14-new-ui/h-lineup-screen/2-tactics/
owner:
assignee: claude
needs: rom
---

# E14.h.2 Tactics screen (T358 02/87): formation and substitutions with player cards

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
T358's tactics screen (decoded, `../NOTES.md`): "⚽ Сменить расстановку? Да Нет" over a field with the positions (GK, DF, MF, FW, the
players' faces, 1P mark) and the list 2—1—2 / 1—2—2 / 2—2—1; "⚽ Сделать замены? Да Нет" over six cards in two columns: number, name;
HP, strength, speed letter, behaviour icon (values: research/notes/T358-LINEUP.md). It is the original's 02/07 restyled.

## Steps
1. A presentation helper reads the cards' values (roster 01:BD18 through the team's characters); tests against T358-LINEUP.md.
2. The screen: formation choice, swap two players; the result goes into the config's `TeamLineup` before the first half (E14.n at half time).
3. Faces: the original's face tiles (05:BD38) if the UI can draw CHR; otherwise names only, noted.
