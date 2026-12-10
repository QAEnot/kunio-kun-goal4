# E22.b: notes

## Captures
- T358: Mednafen copy in the scratchpad (the developer's D:\NST untouched), main menu Команда1 = CPU (CPU на CPU), 2-minute halves,
  +овертаймы +пенальти; snapshots (F9) every second, later at fast-forward. Kept in `artifacts/t358/dev/e22b/` (git-ignored):
  - t358-0331, t358-0332: "GOAL!" band over the field (sub-screen 3);
  - t358-1166/1169/1171: 00/05 after a goal (score 0-1);
  - t358-0229, t358-0233: 00/08 half time;
  - t358-1272 (last field frame), t358-1280 ... t358-1309: 00/0A victory, JAPAN 1-2 ITALY.
- Client: `godot/Scripts/Loop/MatchRunner.cs` now also saves 00/05 and 00/0A (every 40 frames; the autoplay's pads stay empty on
  00/0A so it is not skipped): flow-match-0005.png, flow-match-000A-040 ... 160.png, copied next to the T358 ones.

## Comparison (client = the original's PPU picture)
| Element | Client (original) | T358 |
|---|---|---|
| After the goal, on the field | nothing seen (not captured; check in E22.c) | black band, orange "GOAL!" ($27, $37) over the HUD rows |
| 00/05 layout | crowd, scoreboard, band, ground, one running player | the same layout, camera pan |
| Band | green, TECHNOS white | blue $12, TECHNOS white |
| Scoreboard digits | white dots | orange dots $26/$27 |
| Ground | orange dirt | striped grass $2A / $1A |
| Crowd | original colours | $26 red faces, $3B, $21 (slightly different mix) |
| Figures | original sprites | T358 sprites (pack sheets exist, E12.f/E16) |
| 00/0A | scoreboard + two players celebrating | same stadium, the winner jumping, names in Latin capitals |
| Window | 256 wide with black bars at 416x234 | 256x224 (fill is ours, E22.a) |

## What the pack lacks
- The stadium's T358 palette and ground tiles (and attributes) for 00/05, 00/08, 00/0A, 00/0C: to be read from the T358 ROM by the
  pack builder (as `T358Title`), never committed.
- The "GOAL!" band tiles/font and its timing.

## Hypotheses
- The layout and the camera are the original's code; only CHR, palette and sprites differ (all frames match the original's
  positions). Not traced in the hack's code.
- The goal screen 00/05 lasts about 1-2 s; it was missed at one snapshot per second at normal speed and caught at fast-forward.

## Refined
- E22.c: steps for the band, palette, ground, figures, fill; E22.d builds on E22.c's stadium.

## Tests
- Client flow smoke with KUNIO_SCREENSHOTS: KUNIO SMOKE FLOW ok (0-10), shots 0005, 0008, 000A-040...160.
