---
id: E7
title: Content packs and mods (teams, players, shots, graphics, music)
depends: 
---

# E7. Content packs and mods

Requirement 6 of the plan: a resource system for field graphics, team graphics, music (NES synthesis, `.nsf`), team
and player characteristics in JSON, and special-shot trajectories in JSON. Packs: the base classic pack (E8) plus
mods that override parts of it.

Order: a (format spec, M1) → b (loader, M1) → c (team/player data survey, M3) → d (shot trajectory survey, M3) →
e (NSF playback, M3) → f (graphics import/export, M3). Leaves c..f split their own work into more leaves.
