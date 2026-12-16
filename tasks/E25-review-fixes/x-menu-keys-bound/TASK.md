---
id: E25.x
title: "Menu keys: Enter and Space confirm in menus even when the game bindings use them"
status: ready
estimate: 30m
depends:
scope: godot/Scripts/Input/PadReader.cs; godot/Scripts/Ui/UiScreen.cs; tasks/E25-review-fixes/x-menu-keys-bound/
owner:
assignee: claude
needs:
---

# E25.x Menu keys win over the game bindings

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
In every UI menu Space is A and Enter is Start (E25.b, developer 2026-12-15) whatever the pads are bound to, and on a list whose
rows are activated by A (settings menu, options lists) Start (Enter) confirms too. Developer 2026-12-16: "Enter and Space do not work
in the menu".

## Context
E25.b added `PadReader.MenuKeys`, but a menu key is read only if no pad binds it. The developer's `settings.cfg` has
`pad0.start="Space"`, `pad0.a="K"`: Space gave Start, Enter gave Start, and `UiScreen.Press` activates a row (`UiActionRow`) only on A;
Start raises `Started`, which only the main menu, match settings and weather screens listen to. So neither key did anything there.

## Read first
- `godot/Scripts/Input/PadReader.cs` (`Held`, `MenuKeyMap`, `Bound`); `godot/Scripts/Ui/UiScreen.cs` (`Press`).

## Steps
1. `PadReader.Held`: with `MenuKeys`, on pad 0 a key of `MenuKeyMap` gives only its menu bit (its pad-0 binding is skipped); a key
   bound on pads 1-3 keeps its binding there (two players in the team select).
2. `UiScreen.Press`: Start acts as A when nobody listens to `Started` (screens with their own Start keep it).

## Do not
- Do not change the match readers (no `MenuKeys`) or the saved bindings.

## Verify
Client build and smoke (`task.py finish`); physical keys are not driven by the smoke.

## Done when
- [ ] Both steps in, client builds, smoke passes; `NOTES.md`; committed with `E25.x: …`.
