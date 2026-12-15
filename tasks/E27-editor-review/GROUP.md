---
id: E27
title: Team editor revision from the developer's review (2026-12-15)
depends: E7
---

# E27. Team editor revision (developer's review, 2026-12-15)

The developer's list (2026-12-15, Russian, in short: now / wanted):
1. The "new team" button sits on the selected team's tab / it belongs over the team list, pinned (does not scroll).
2. The team's roster is not shown / the Team tab's free area shows the sprites of the whole roster in a neutral pose.
3. Supers are not visible anywhere (a trajectory on the Team tab, no animation) / a separate tab "Супер-удары": a list of supers with
   a "Новый" button on top of it, an animated preview, export of a super as a sprite sheet + JSON (trajectories, power, phases).
4. The art template holds every frame of every character (816 cells, 864 x 4672, many repeats) / one copy of the repeated parts and
   per character only its own tiles, a much smaller file.

Developer's answers (2026-12-15):
- **A new super is fully own**: phases with own numbers (speed scale, vertical speed, timer, touch-down wait) and own ball graphics
  (sprite sheet import). This lifts the 2026-12-10 deferral of "supers composed of phases" (E7 GROUP.md). Core gets a per-match
  super table (the TeamRecord move, research/notes/SHOT_DATA.md §3.2); the classic game stays byte-equal.
- **The super preview plays the kicker and the ball**: a player of the selected team kicks, the ball flies with its own frames,
  top and side views, play / pause / step.

Survey for item 4 (scratch count over the pack's sprite image, 2026-12-15): the 136 player frames with heads use **36 distinct head
compositions** (same head tiles, flips and relative offsets), **26** when a mirrored composition counts as the same; bodies are
shared by all characters of a team (131 distinct body compositions, locked in the template).

## Order
a (list button, roster) → b (compact template) → c (supers tab, preview) → d (super export) → e (custom super format, design) →
f (Core per-match super table) → g (loader, hash, ModWriter) → h (editor: new super, phases, ball art) → i (match draws custom
super ball art; netplay smoke).
