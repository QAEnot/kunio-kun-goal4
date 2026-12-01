# E13.b notes (not started; preparation)

- `ClassicMatch.NewMatch` (E3) drives the original menus (`ClassicStartBuilder`); the card forbids that here, so the menu exit chain
  has to be rebuilt: 05:BB47 (clear scores, half counter), weather options before BB66 (`$0603` is derived from the rain there), BB84 (field
  record `$05F2-$05F4`, `$05E5` from `$05FB`), far $1F / 01:BC12 (stats and roles). See `research/notes/MATCH_OPTIONS.md`.
- Config -> bytes (E12.b): rain, wind `$0494`; lightning bits 2-3 and tornado bits 4-5 of `$0495`; humidity high nibble and
  surface low bits of `$05FB`. Bits 0-1 of `$0495` = wind direction in the original (random both ways: developer). `$05C1` = minutes.
- Open: bot speed (`$070B` is T358's own byte), overtime, more than 4 humans (E6), CPU vs CPU, team id numbering (14 teams),
  goalkeeper / position to object (E12.e), 100 % humidity (not pressed in T358; $50 in the original menu).
