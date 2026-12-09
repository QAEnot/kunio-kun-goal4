---
id: E22
title: Screen and menu polish after the developer's review (2026-12-09)
depends: E14, E18, E19
---

# E22. Screen and menu polish after the developer's review (2026-12-09)

The developer's list (2026-12-09), in short: every screen fills the window; a settings screen in the game's style
reachable at any time (Esc), with an animated cheerleader somewhere; Ctrl+R resets; intro, presentation (ship), menu,
goal and victory screens fill the window, goal and victory in T358's graphics; menu sounds (move, choose, cancel) from
the original or T358; chosen menu items red like used teams; team select: up/down must not change the team while the
stats are shown; half time 1 minute added (default stays 2); every menu in the game's style.

Decisions of the same day (answers to the plan's questions):
- **Full window:** the 256 x 240 picture scales to the window height with square pixels; the side bars take the
  screen's background colour. No re-layout of screens for wide windows.
- **Ctrl+R:** back to the title screen, as the console's Reset (the match or menu is dropped). In a network game it
  first leaves the room, after a confirmation.
- **Settings on Esc:** an offline match pauses while they are open; a network match keeps running (the player stands),
  and leaving the room becomes an item of that screen (today Esc leaves at once).
- **Goal and victory screens:** as T358 draws them (captured in the emulator, as E18.a).

What exists: the UI kit and NES-style screens (E14.a, E18.f), `UiScreenView` (a scaled 256 x 240 texture), the Fill
view of the match (E19), the T358 menu sprites incl. the cheerleader (E18.d), the Godot-controls Options, Join and
Lobby scenes (E4, E5.m), menu music (E14.o).

Order (one chain, one agent): a window fill (touches every screen) → i red items and stats view → k 1-minute half →
g Ctrl+R → h menu sounds → b goal/victory survey → c goal → d victory → e settings screen → f Esc anywhere →
l network screens → m boot screen and dialogs.
