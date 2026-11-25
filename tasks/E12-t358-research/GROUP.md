---
id: E12
title: T358 ROM hack as the reference for the new modes
depends: 
---

# E12. T358 ROM hack as the reference for the new modes

Milestone M1.5 (Plan of 2026-11-25 (developer's decisions: `docs/EXECUTION_PLAN.md`, "Решения 2026-11-25").).

The developer's ROM hack "Goal 3 NST [T358]" (private, `research/roms/`, never committed) already has the new menus,
penalty modes, overtime, weather settings and the new HUD that the developer wants. It is the evidence for E13/E14,
in the same way as the original Japanese ROM is for Core: read its code, record traces, port the behaviour.

Header seen on 2026-11-25:
- iNES `4E 45 53 1A 80 00 C2 00 …`, i.e. "2 MiB PRG, CHR-RAM, mapper 12, battery";
- the file is 10 MiB.

So the header is probably not accurate (a flash-cart mapper is likely). E12.a must establish the real format first.

Order: a → b → c, d, e.
