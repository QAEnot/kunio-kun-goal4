# E18.b notes: client screenshots of every non-game screen

## Files
- `godot/Scripts/Debug/FlowPilot.cs`: `FlowPilot.Shots`; with it (and `KUNIO_SCREENSHOTS`) the whole-game flow saves
  `flow-NN-<Scene>-p<press>.png` (canvas size 256 × 224, NES colours through the pack palette): the first visit of each scene before
  each of its first 6 presses, every locker room visit once, the results. On the first locker room it opens Tactics, Weather and
  Music (cursor: Down within a column, Right across, as T358 / 05:90D2), then plays on.
- `godot/Scripts/Boot/RomPicker.cs`: `--smoke-shots` (with `--smoke-flow`) sets `FlowPilot.Shots`.
- `scripts/Test-GodotClient.ps1`: `-Shots <dir>` = the flow with shots into that folder (sets `KUNIO_SCREENSHOTS`).
- Scope: the card's scope gained `godot/Scripts/Debug/FlowPilot.cs` (the flow driver lives there; coordinator's change).

The existing screen smokes also write their `e14*.png` into the same folder (other states: autoban question, versus, tactics
assignment, weather in the match).

## Screens covered (`artifacts/client/screens/`, private)
| Client scene | Files | T358 counterpart (E18.a) |
|---|---|---|
| MainMenu | flow-00/01, e14b-main-menu | 02/81 |
| TeamSelect | flow-02..07 (autoban, picks), e14c-team-select | 02/85 |
| MatchSettings | flow-08/09, e14d-match-settings | 02/86 page 1 |
| Weather | flow-10/11, e14e-weather, e14e-weather-match | 02/86 page 2 |
| versus (in the match scene, the original's PPU frame + T358 emblems) | e14m-versus | 02/83 |
| LockerRoom | flow-12, 14, 16, 18, 19, e14h1-locker-room | 02/84 |
| Tactics | flow-13, e14h2-tactics, e14r-assign | 02/87 (and its "План на игру" page: no client counterpart) |
| Forecast | flow-15, e14h4-forecast | 02/88 |
| Music | flow-17, e14h5-music | 02/8B |
| Results | flow-20, e14g-results | 00/0A scoreboard + the series screen |

Not shot by the flow, with the reason:
- Title / intro: the client opens at the main menu; the original's title runs only in the `--smoke-play` power-on path.
- Half-time scoreboard (00/08) and the 00/0C draw screen: they are the original's console frames inside `MatchRunner`, saved
  only by step number (`KUNIO_MATCH_SHOTS`); a shot by screen id needs a change in `godot/Scripts/Loop/` (outside scope).
- Information (02/89): the client has no such screen (the item is disabled).
- Penalty screens: the flow plays 1 vs CPU without penalties (a draw is not forced).

## First look (for E18.c)
- No characters on the client's team select, locker room and music screens (T358: two players and the ball, coach and captain,
  the cheerleader).
- Background: client blue ($01-like bright) against T358's dark navy; T358 has frames (boxes) around the menu blocks.
- Layouts differ (team select lists, locker room board with legs, music list with numbers 1-16 on the left, forecast as a table).

## Tests
- `./scripts/Test-GodotClient.ps1 -Shots E:/kunio-kun/artifacts/client/screens`: build ok, all screen smokes ok, `KUNIO SMOKE FLOW ok`
  (screens MainMenu > TeamSelect > MatchSettings > Weather > MatchRunner > LockerRoom > Tactics > LockerRoom > Forecast > LockerRoom >
  Music > LockerRoom > MatchRunner > LockerRoom > MatchRunner > Results), 21 flow shots, 1 min 30 s.

## Done when
- [x] Every client non-game screen saved, or listed with the reason.
- [x] `NOTES.md` written; `status: done`, owner cleared, committed.
