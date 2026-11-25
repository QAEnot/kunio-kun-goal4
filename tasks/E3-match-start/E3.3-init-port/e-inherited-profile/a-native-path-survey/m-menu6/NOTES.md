# E3.3.e.1.m notes

## Files
- `src/Game.Core/Start/ClassicMenuScreen6.cs` (new): `Step` (05:9357, states 9403/9414), `Leave` (97C3).
- `src/Game.Core/Screens/HalfTime/ClassicMenuScreen7.cs` (outside scope, one word): `Scroll` (9C05) is `internal`.
- `tests/Game.Core.Tests/Start/MenuScreen6Tests.cs` (new); `StartRoute.Step` (MenuScreen5Tests.cs) dispatches sub 6.

## Confirmed (ROM)
- Menu 1 (entry 3, 86AA → 02/06) and menu 5 (8CEE) lead here.
- 9357: fresh 80DF + 9396; 94C2; $EC..$EF := $F0..$F3; EC8F over 05:9382: 0/1 9403 (fade-in, then state += 2),
  2..9 9414.
- 9414: cursor off → 0; 817E (codes 0..8), table 05:9426: Start 9438 (sound $33, 97C3); A 9443 (sound $33; rows
  4 and 9 → 97C3, else next row); B 9456 (sound $34) and up 946F (sound $32): 95E6, state = 05:94AE[state], 955D,
  9C05, RTS; down 9480 (sound $32) the same with 05:94B8; left/right 945E (sound $32, 81DD, 95E6, 96AA); then 949A
  (9C05, 822A, 828D A = 0, EB8C, 8014).
- 97C3: D047, D062, $05F2 &= $0F, BB47, BB84, 800F (far $1F + team stats), $055A = 05:A6D1[$0529]; $57 bit 6 →
  $59 := 3; else $58 := $59 := 0 (match start).

## Tests
- `MenuScreen6MatchesRom`: 2000 far $12 calls match, 4608 NMIs; routes from power-on through menu 1 (and menu 5);
  paths: fresh, fade-in, rows 2..9, A next, A leaves (rows 4/9), Start → match, Start → menu 3, B, up, down,
  left/right, idle. Core 451 passed / 5 skipped.
