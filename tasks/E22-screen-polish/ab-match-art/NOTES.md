# E22.ab Match art and diagnostics

## Confirmed
- The Japanese status strip in E33.g/e14e-weather-match.png came from RomPicker.WeatherSmoke. Its isolated frame source lacked a HUD and a player image. The normal MatchRunner configures both. The stadium editor smoke also omitted them. The HUD and commentary screenshot tests used the localized panel but left the SpriteLayer on the original art. Their PNG writer folded every pixel to six bits.
- A separate omission affected playable classic career. MatchRunner installed the T358 player image without the stadium image. ClassicPresentation requires both to replace the original figures at half-time and on goal screens. The stadium image also selects the goal band and victory board.

## Changes
- T358Players.WithDefaultKits and PpuFrameSource.UseClassicArt provide the shared setup for career and previews. MatchRunner now includes stadium art in career. The fallback for packs missing art remains available. No kit picker, language setting or simulation changes.
- CareerView checks a lit half-time frame for actual T358 player pixels in addition to the two field frames. RomPicker and StadiumEditor.Objects render diagnostic matches with the localized HUD, default kits and extended RGB. WeatherSmoke discards unused frames as it steps.
- CommentaryTests and HudTests use the pack sprites. StartScreenshots.SavePng accepts the extra colours for those frames, keeping the six-bit path for console references.

## Verification
- [x] Game.Presentation.Tests HudTests|CommentaryTests|T358StadiumTests passed 33/33. Inspected Classic and Wide output, including a free kick.
- [x] Godot headless wide flow with the local classic pack passed from intro through both halves, a goal, half-time and results (1-10). The career smoke independently passed both halves and the new half-time check. Inspected local pictures in artifacts/E22.ab. The career fixture presets a lead. The in-play goal and victory captures are from the minibattle flow.

## Handoff
The artwork's English HALFTIME and GOAL! lettering stays as in the pack. Reference captures of the original console deliberately retain its visuals. E33.g is a historical output folder. Use E22.ab for the corrected screenshots.
