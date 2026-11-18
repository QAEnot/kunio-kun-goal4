---
id: E4.3
title: Port the presentation code (leaves from E4.1)
depends: E4.1
---

# E4.3 Presentation port

Literal ports of the original's frame code (the NMI, the IRQ HUD split, the VRAM uploads, the
presentation leaves of the logic step), writing to a `PpuBus` (E4.3.a) instead of hardware
registers. Survey and sizes: research/notes/PRESENTATION.md.
