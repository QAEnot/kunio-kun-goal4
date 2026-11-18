# E1.7.c notes

Files: `src/Game.Core/Screens/HalfTime/ClassicMenuScreen8.cs`, `tests/.../Screens/ClassicMenuScreen8Tests.cs`,
shared checker `tests/.../Screens/MenuScreenRomCheck.cs` (menu 7 test moved onto it);
`ClassicHalfTimeMenu.Figure` internal, routing of $59 = 8.

Confirmed (ROM differential, 3000 states: 2733 compared, 766 entries; 266 exits through D062 skipped,
1 PPU fade read):
- A0F4 entry: object 0 = figure with movement 8 at (X $28, Y $B8), sprite banks $26/$27, text drawing
  with NMI/rendering off (ECA9/EE71/ECC1 … ECCB/EE65), sound 2.
- 05:BE34 is a CHR-to-name-table copy: it maps CHR banks $74/$75 at PPU $0000 (MMC3 R0/R1) and reads
  text rows from pattern memory (05:BFA2 team names by $0529 or ($052D & $0F) + 4 or entry 4 when
  $054A bit 7 is clear; 05:BF55 by $0603 bits 5..7), so it is deterministic ROM data, not VRAM state.
  The rows pass through $0696.. which therefore end with the last row copied.
- Texts by $0603 (A23B), $0495 bits 0..1 (A24B), $0494 bits 4..6 (A251/A255), $0495 bits 2..5 (A279 lines).
- State 1: any of A/B/Select/Start of the team's pad → sound $33, fade out (D047/D062), $59 := 4.

Generator bounds (game states): object 0 movement 8, $0529 < 20 (05:BFA2 has 20 entries; other indices
read sprite CHR banks R2..R5 that live in the mapper, Core throws), mostly no buttons.

Hypothesis: the screen shows match information (team name, weather/field from $0603/$0494/$0495).
