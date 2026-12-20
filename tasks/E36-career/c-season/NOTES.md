# E36.c - Offline classic season

## What changed
- Game.Core/Flow/ClassicCareer.cs and ClassicCareerTests cover season options, match setup, forecast, bracket, game history, save version 4 and regulation ties. Older saves default to normal, solo. Pending weather uses the seed from before the meeting. Talk and calls advance the match seed without changing the field.
- Godot CareerScreen, CareerSeason, CareerLocker, CareerView and MatchRunner integrate the existing music and forecast screens and sound image. RU/EN strings in data/text. The mode still has its own game flow. No network changes.
- Start in Classic career, New career. Up/Down selects rows, Left/Right changes player count or difficulty, Start confirms. The captain navigates. Select shows season history. The left column in the locker room covers play, swaps, meeting and tactics. The right column covers calls, forecast, music and records.
- A win is +, a defeat is -, an unused meeting is a dot. The cup screen lists the five ties by round and shows ? until the respective winner is known. The season report includes both stages' totals. Points come from qualifying games only. Only one career is kept. Starting over requires explicit confirmation. No mid-match checkpoint.

## Sources and interpretation
- The [manual transcription](https://setsumei.cloudfree.jp/famicom/nekketsusoccerleague/nekketsusoccerleague.html) describes 1P captain / 2P goalkeeper in co-op. The league pad tables 05:BD02 and 00:BDB9 map these to field objects 0 and 10. Tests check both the control bits and the actual assignments.
- Normal remains the previous default. Exposing all three original difficulty values before the season is a client choice. The old ClassicStartBuilder automation covers only the $81 solo route. Scoring uses 05:B3DE. Easy switches to normal in the cup per 05:B3C7. Pairs use 05:B501 and existing bracket winners. The forecast reads ClassicStartReset before menu choices and ClassicSecondHalfSetup.Wetness at the break.
- New screens, conversations, ending summaries and a JSON slot are adaptations. Original password entry, text timing and cutscene reproduction are outside this client design. No emulator timing equivalence claim for menu choices.

## Verification
- 50 Game.Core.Tests and 40 Game.Content.Tests passed in filtered runs. Covers all rivals, three difficulties, solo and co-op including two actual tied fixtures ending in shootouts, weather after a conversation and reload, seeding, cup results, failed qualification, gifts, calls, font coverage and EN/RU IDs.
- The regular Godot smoke writes a unique temporary slot, plays two short halves with a goal preset, changes formation at half-time and loads the slot via the normal JSON path. KUNIO_CAREER_SEASON=1 extends it through the cup with the local classic pack. The 20-game run reached the championship, loaded the final save, cancelled an overwrite and restarted in local co-op. It uses short halves and a 1-0 lead for progression. The tests drive the UI and frame source directly. They do not operate physical controllers.
- Screenshots are local in artifacts/E36.c. The public release package was not changed.

## Handoff
The offline classic season is playable through its endings. New Challenge remains a separate concept. A physical two-pad play session would be useful for tuning the controller experience.
