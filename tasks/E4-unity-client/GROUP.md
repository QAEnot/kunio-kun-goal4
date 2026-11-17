---
id: E4
title: Offline Unity client (4 local pads)
depends: 
---

# E4. Offline Unity client

Unity shows what the original would show and feeds pad input; it contains no game logic.
Architecture: Game.Core (simulation) → Game.Presentation (engine-independent port of the NMI /
PPU-upload / sprite code, producing a PPU state) → software PPU renderer (frame buffer 256×240) →
Unity texture. All graphics come from the user's ROM at runtime; nothing is extracted into the repo.
