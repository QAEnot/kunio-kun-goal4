---
id: E22.l
title: Network game screens (Join, Lobby) in the game's style
status: todo
estimate: 60m
depends: E24.d
scope: godot/Scripts/Net/; godot/Scenes/; data/text/; tasks/E22-screen-polish/l-net-screens-style/
owner:
assignee: claude
needs: 
---

# E22.l Network game screens (Join, Lobby) in the game's style

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
Join and Lobby are built with the UI kit (NES-style rows, cursor, pad navigation) instead of Godot controls, with the same functions.

## Context
The developer: "Обернуть все меню в стилистику игры." E5.m made them with plain controls. 2026-12-09: no longer waits for
E22.f (the Esc overlay is independent of these screens; the netplay line goes first).

## Read first
- `godot/Scripts/Net/JoinScreen.cs`, `LobbyScreen.cs`; the UI kit.

## Steps
1. Join: address, port, key (hidden), name, host/join/reconnect; text entry in the UI kit.
2. Lobby: numbers, ready, team, kit, start, players.
3. `--smoke-netplay` still passes; screenshots.

## Do not
- Do not edit files outside `scope:`.
- Do not change the protocol.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: `--smoke-netplay` passes.

## Done when
- [ ] Join and Lobby look like the game's menus; screenshots in NOTES.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.l: …`.
