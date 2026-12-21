# E36.d Classic career field kits

## Changes and evidence
- MatchRunner.OpenMatch and CareerView.Smoke now call PpuFrameSource.UseCareerPlayers on each fresh field. Previously they loaded the player art alone. SpritePalettes.Update then filled both kits from sprite palette colour 2, white for every team (E20.h).
- Use the two existing KitPick.Default sets for field players and keepers, matching the career locker room for Japan. All opponents use the second kit. This is a presentation choice. No minibattle picks, save data, network state or simulation changes.
- Without T358 art, use KitClash.Darkened for both types of guest player. The palette-free debug path stays unchanged.

## Verification
- [x] Game.Presentation.Tests KitPick|MatchKits|KitTests passed 11/11. Game.Core.Tests ClassicCareer passed 19/19.
- [x] Test-GodotClient.ps1 passed with the local classic pack. The career smoke checks the actual on-field palette rows of all twelve players against the default shirts, shorts and shades and requires visible shirt pixels from both sides in both halves. Inspected both wide screenshots in local artifacts/E36.d.
- [x] A temporary 4:3 frame probe tested all 12 opponents. It stepped quietly with periodic A input to live play, then sampled a rendered field frame. The old setup gave #FFFEFF for both teams in 12/12 matches. The new setup gave #FCFCFC and #34C0DD in 12/12, or #FFFEFF and #9F9E9F with the sprite image omitted. Both keepers followed their team.

## Handoff
No open hypotheses about the colour mismatch. Keep the two defaults unless per-opponent colours are requested.
