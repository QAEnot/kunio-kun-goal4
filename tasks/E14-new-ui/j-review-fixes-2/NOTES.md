# E14.j notes

## Files changed
- `src/Game.Presentation/Modern/SpriteLayer.cs`: `Build` returns before clearing the parts while `$5C` bit 7 is set.
- `src/Game.Presentation/Modern/Hud.cs`: the human's number on the map has no box: white digits drawn over a one-pixel black outline,
  kept one pixel inside the map.
- `tests/Game.Presentation.Tests/Modern/SpriteLayerTests.cs`: `PauseKeepsTheLastParts`.
- `tests/Game.Presentation.Tests/Modern/HudTests.cs`: no team-coloured box behind the number.

## Confirmed
- 04:8031-8035 returns at once while `$5C` is negative, so the original does not rewrite OAM in the pause and the last sprites stay
  on screen (the classic 4:3 path, `ClassicSpriteOam`, already did the same). The 16:9 sprite layer cleared its parts first, so the
  players vanished there.

## Tests
- dotnet: Core 600 / 5 skipped, Presentation 168 / 5, Content 52, Oracle 87 / 1, Audio 51; 0 failed.
- Godot smoke `-Play -Skip 3000 -Autoplay`: all KUNIO SMOKE lines ok; `-Screen wide -Perf`: over8ms=0, max 6.0 ms.
