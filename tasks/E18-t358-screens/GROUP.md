---
id: E18
title: Non-game screens look like T358 (layout, sprites, backgrounds)
depends: 
---

# E18. Non-game screens look like T358 (layout, sprites, backgrounds)

Developer, 2026-12-07: "Давай приведём визуальный вид игры к визуалу Т358, имею ввиду все расположения спрайтов на
разных не игровых экранах". Scope chosen by the developer: **all non-game screens** (title, main menu, team select,
match settings and weather, team presentation, locker room and its sub-menus: tactics, weather forecast, music; the
results and the penalty screens; any other screen outside the field).

E14 built these screens from the developer's description, screenshots and the original ROM (`godot/Scripts/Ui/`).
E18 makes them match the hack's picture: where every sprite, text block, frame and background is, and which
characters/objects are drawn.

Rules:
- The hack is the reference for the **picture**, read with `T358Machine` (`research/T358Sprites`), since Mesen cannot
  run it. For behaviour (what a row does) ask the developer first ([[t358-usage]] rule: `research/notes/T358.md`).
- Everything taken from the hack is ROM-derived: the client loads it from the locally built pack (E8 rule), never from
  the repository.
- The original menus stay in Core for the tests (E14.g).

Order: a, b (captures, parallel) → c (survey: compare and split into one leaf per screen) → the leaves; d (characters
on the menu screens, moved here from E14.s) is re-scoped by c.
