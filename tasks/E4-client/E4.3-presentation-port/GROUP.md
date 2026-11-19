---
id: E4.3
title: Port the presentation code (frame code of the original)
depends: E4.1
---

# E4.3 Presentation port

Literal ports of the original's frame code. They write to `PpuBus` instead of the hardware, and
the verified `ScanlineRenderer` renders the result. In scope:
- the NMI;
- the IRQ HUD split;
- the VRAM uploads;
- the presentation leaves of the logic step.

Survey and sizes: `research/notes/PRESENTATION.md`. **Every leaf follows `CONTEXT.md` in this
folder** (conventions, ROM test recipe).

Shared code that already exists (read only for the leaves):
- `src/Game.Presentation/Port/PpuBus.cs`;
- `ClassicBanks.cs` (07:EED3/EE7D/EE9A, verified);
- `tests/Game.Presentation.Tests/Port/PortTestKit.cs`.

## Order (dependencies)

```
independent, can run in parallel:
  c  VRAM queues EFE5 / D61A / F340        d  field columns F0CE
  t  goal display F166                     q  far $04 footprints 01:B0B9
  k  far $03 setup text 03:A995            e/f/r/s  weather D993+D891 / DB78 / DA81 / DCB1
  o  IRQ HUD split schedule                g  far $01 objects → OAM
  h  far $11, DE0B, F3A5                   i  DE47 graphics stream
  j  E3D9 field name tables                l  E8E6 name-table decoder
  m  Core per-NMI frame hook
then:
  w  F0B4 dispatch + E170 status bar   (needs d, t)
  u  E828 screen loader                (needs l)
  p  EFAD dispatcher                   (needs c, w, q)
  b  NMI frame                         (needs p, e, f, r, s)
  n  ClassicPresentation host          (needs b, o, g, h, i, j, k, u, m)
```

When this epic is done, the Godot client (E4.4) shows the original picture for a full match.
The ROM is still read at that point; epic E8 moves all ROM reads to the content pack later.
