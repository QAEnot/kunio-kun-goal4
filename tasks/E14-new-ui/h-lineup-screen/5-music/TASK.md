---
id: E14.h.5
title: Locker room "Музыка" (T358 02/8B): the team's music
status: todo
estimate: 60m
depends: E14.h.1
scope: godot/Scripts/Ui/Screens/; src/Game.Audio/; E14-new-ui/h-lineup-screen/5-music/
owner:
assignee: claude
needs: rom
---

# E14.h.5 Locker room "Музыка" (T358 02/8B): the team's music

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
T358's screen (decoded, `../NOTES.md`): "⚽ Выбери музыку своей команде", a list (Рандом, Ромхак1-5 and tune names). Developer, 2026-12-02: the music comes from T358 (read from their T358 ROM into the local pack, not committed): find T358's tune
table and sound data for this list, and how the team's choice is stored and played.
