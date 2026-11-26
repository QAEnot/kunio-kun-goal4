# E11.a notes

## Files
- `research/notes/MODERN_VIEW.md` (new): background map, camera and vertical extent, sprite chain, with ROM
  addresses and the ports that implement each part.
- `tasks/E11-modern-view/c-all-sprites/TASK.md`, `d-widescreen-view/TASK.md`: steps and the canvas proposal from
  these findings; E11.c scope now includes `Port/ClassicSpriteOam.cs` (refactor into a per-object emitter).

## Confirmed (ROM and ports)
- **Field map.**
  - Pages of 32 × 30 tile rows in bank `$5F3`; page table at `$8014 + 2·$5E5`, attributes at `$801C`.
  - 8 pages plus 8 puddle variants: 4 across (1024 px) × 2 down (30 + 16 rows = 368 px).
  - Read from the ROM for `$5F3 = 2`, `$5E5 = 0`: table $8024, pages $8064.. every $3C bytes.
- **Name tables.** Horizontal mirroring, 256 px wide; the scroll column stream is 07:DE47 → F0CE.
- **Camera clamps.** In play X $40..$2C0 and Y 0..$AF; on score sub-screens X $30..$1D0 and Y = 0. The HUD split is
  at line 184, so the field shows 184 lines. The sprite line limit is `$56 = $B1`, set at the kickoff field setup.
- **Sprite chain.** EB8C (list, visible objects only in a match) → 04:B204 (8-bit screen positions, culling,
  visibility flags, depth sort) → 03:BF23 (the flicker: list reversal or group rotation on even frames) → 04:8031
  (OAM, 64 limit, 0/255 edge cut, `$56` line cut, 12 slots kept for weather).
- **The visibility flags `$D9..$EB` are simulation state**: contact, surfaces, AI, markers and footprints read them.
  The wide view must not change them, so objects outside the 256 px window keep their original behaviour (for
  example, no footprints).

## Hypotheses
- The page tables of the other grounds and variants have the same layout (not read here).
- The 416 × 234 canvas is a proposal for E11.d.

## Tests
- Documentation only; no code changed. `python scripts/tasks.py --check`: no warning.

## Handoff
- E11.b: build `FieldLayer` from the map; mirror the non-stream name-table writes (footprints, goal display) by
  column modulo 32 in the window.
- E11.c: per-object emitter refactor; the modern list ignores visibility; depth order without the flicker.
- E11.d: canvas 416 × 234 (field 184 + HUD 50), view clamped to 0..608.
