---
id: E22.n
title: Network lobby screens fill the window
status: todo
estimate: 20m
depends: E22.l
scope: godot/Scripts/Ui/UiScreenView.cs; godot/Scripts/Net/; tasks/E22-screen-polish/n-lobby-fill/
owner:
assignee: claude
needs: 
---

# E22.n Network lobby screens fill the window

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
The lobby's game screens (draft, team select, locker room, kit, tactics, room info) scale to the window like every other screen.

## Context
The developer (2026-12-09): "Экран лобби не масштабируется под окно". The lobby adds its screens from code as children; their anchors
are full rect, but their offsets stay 0 x 0, so the picture is drawn 1:1 in the corner.

## Steps
1. `UiScreenView` sets anchors and offsets to the full rect.
2. The netplay smoke checks that the lobby's screen has the lobby's size.

## Verify
`--smoke-netplay`: hashes-equal, draft=ok, fill=ok.

## Done when
- [ ] The lobby's screens fill the window.
- [ ] `NOTES.md` written.
- [ ] `status: done`, owner cleared, committed with `E22.n: …`.
