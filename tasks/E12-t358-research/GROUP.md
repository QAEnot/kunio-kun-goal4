---
id: E12
title: T358 ROM hack as the reference for the new modes
depends: 
---

# E12. T358 ROM hack as the reference for the new modes

Milestone M1.5 (Plan of 2026-11-25 (developer's decisions: `docs/EXECUTION_PLAN.md`, "Решения 2026-11-25").).

The developer's ROM hack "Goal 3 NST [T358]" (private, `research/roms/`, never committed) already has the new menus,
penalty modes, overtime, weather settings and the new HUD that the developer wants.

**Developer's decision (2026-11-25): use it selectively.**
1. For each mechanic, first ask the developer.
2. Then use the original ROM; menus, HUD and rules follow the developer's description and screenshots.
3. Read or trace the hack only for what the developer does not know: certainly the font (E15.b) and probably the
   penalty shootout (E12.c).

Each leaf below starts with "Ask the developer"; a leaf whose questions are all answered closes without reading the
hack.

Header seen on 2026-11-25:
- iNES `4E 45 53 1A 80 00 C2 00 …`, i.e. "2 MiB PRG, CHR-RAM, mapper 12, battery";
- the file is 10 MiB.

The header is accurate for the developer's emulator (E12.a, `research/notes/T358.md`): mapper 12, 8 MiB CHR ROM, and an
extended 6502 enabled by header byte 13.

Order: a → b → c, d, e.
