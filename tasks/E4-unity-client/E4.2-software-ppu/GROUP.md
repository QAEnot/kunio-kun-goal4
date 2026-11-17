---
id: E4.2
title: Software NES PPU renderer
depends: E4.0
---

# E4.2 Software PPU

An engine-independent renderer: PPU state (CHR through MMC3 banks, name tables with mirroring,
palettes, OAM, scroll, PPUCTRL/PPUMASK) → 256×240 indices/RGBA. Faithful to the NES PPU for what the
game uses (no mid-frame tricks unless E4.1 finds raster effects such as an MMC3 IRQ split — then add a
leaf).
