---
id: E1.8
title: Sound driver in Core (bank 00, NMI 07:C308)
depends:
---

# E1.8 Sound driver

The NMI calls 07:C308 → 00:8183 every frame; requests enter through 00:8006 (07:C2E4). The driver's
RAM ($0700..$07E6) is read by game logic once (results screen, `$07E5` bit 1 = music playing), and it
produces the APU register writes the presentation renders. Decision E1.6.b: port it into Core so the
simulation stays deterministic and the client only plays the APU output.
