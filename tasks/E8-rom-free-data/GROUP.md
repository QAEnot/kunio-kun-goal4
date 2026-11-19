---
id: E8
title: Game data without the ROM at run time
depends: 
---

# E8. ROM-free run time

Milestone M1. Decision (2026-11-19, developer): the game ships with a **classic content pack** extracted from
the ROM and distributed non-commercially among fans; the git repository never contains ROM bytes or extracted
data (the pack is built locally by a tool from the developer's ROM).

Approach (keeps bit-exactness without touching game logic): Core and Presentation keep reading through
`ClassicPrgRom`; it can be built from **only the byte ranges the code really reads** (plus CHR) taken from the
pack instead of the whole ROM. Reading an offset that is not in the pack throws, so missing data is found by the
tests, never guessed. Structured JSON (teams, players, shots, E7) later writes into these same tables.

Order: a (inventory of reads) → b (sparse ClassicPrgRom) → c (pack builder tool, needs E7.a format) → d (client loads
the pack).
