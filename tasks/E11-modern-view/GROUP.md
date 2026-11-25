---
id: E11
title: Modern view: 16:9 widescreen, no sprite flicker or limits
depends: 
---

# E11. Modern view: 16:9 widescreen, no sprite flicker or limits

Milestone M1.5 (Plan of 2026-11-25 (developer's decisions: `docs/EXECUTION_PLAN.md`, "Решения 2026-11-25").).

The software PPU (E4.2/E4.3) draws what the console draws: 256 pixels wide, at most 64 sprites and 8 per line, and
the game's own sprite rotation (flicker) when there are too many. E11 adds a second view built from the same frames
and RAM:
- **Wider.** 16:9 shows more of the field; sprites keep their size.
- **No flicker.** Every object is drawn every frame, without the 64/8 limits.

The simulation (Core) is not changed: the view is presentation only, so netplay determinism is untouched.

The developer's rule: any limit of the original platform met on the way is fixed after agreement. Already known:
- the 8 sprites per line limit (setting, E4.7.b);
- the OAM 64 limit and the rotation (E11.c);
- lag frames (Core has none: documented in E3.6);
- palettes per sprite (E16).

Order: a (research) → b, c → d → e → f.
