---
id: E9
title: Typed match state over the RAM image
depends: 
---

# E9. Typed state

Milestone M3. Today the state is the NES RAM image (2 KiB, original addresses), which makes ROM/Mesen comparison exact.
For mods, 12 players and readable code, a typed model (Match, Team, Player, Ball, Clock) is introduced subsystem by
subsystem, with the RAM image kept as an adapter so every existing test keeps comparing bytes.
