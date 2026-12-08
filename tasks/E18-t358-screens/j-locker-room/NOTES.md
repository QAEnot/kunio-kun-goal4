# E18.j notes: locker room as T358 02/84

## Files
- `godot/Scripts/Ui/Screens/LockerRoomScreen.cs`:
  - The title "⚽ Раздевалка" starts at column 9 (x 72), as in the hack, instead of being centred.
  - The half ("1й тайм") is centred over the board on a tile: x = (168 − width / 2) & ~7, so 136. The team name line is gone (T358 has none).
  - The board is drawn as the hack's tiles show it (columns 16-25, rows 6-14, client x 128..207, y 40..107):
    - a black edge, a white band of 2 px, a black line;
    - the green field with 2-px white lines: outline 64 × 40, halfway line, centre circle (14 × 14, by rows), boxes 10 × 24;
    - two legs with feet.
  - New element `Figures`: the coach and the captain of the side at the menu (new `LockerFigures` record: team, side, coach, captain).
  - Items are white when enabled and teal (`UiColors.Other`) when not. The cursor no longer changes the colour.
  - The box frame is 2 px.
  - The cursor starts on В игру.
  - New property `Frame` drives the animation. The constructor no longer takes the team name.
- `godot/Scripts/Ui/Screens/LockerRoomView.cs`:
  - Passes the figures: the config team, the side, and the line-up's characters at position 0 and in goal.
  - Counts 60 frames a second in `_Process`.
- `godot/Scripts/Ui/UiCanvas.cs`, `godot/Scripts/Ui/UiScreenView.cs`: new extra colour `UiColors.Board` (index `$41`), RGB (76, 220, 72). This is the hack's board green, background row 1 of 02/84, not a NES colour.
- `src/Game.Content/Packs/T358Font.cs`: the glyph ♪ from page `$4000`, tile 32 (02/84 cell `$440`).
- `data/text/ru.json`, `en.json`: "Музыка ♪" / "MUSIC ♪".
- `godot/Scripts/Boot/RomPicker.cs`: the locker smoke uses the new constructor and starts from В игру (Up, then Right to Информация).
- `research/notes/T358-SPRITES.md`: new section "Locker room figures 02/84 (E18.j)".

## Confirmed (emulator probe, `T358Machine`, 02/84 on both sides)
- Background cells of `locker-00`:
  - title at row 3, column 9;
  - half at row 5, columns 17-23;
  - board at columns 16-25, rows 6-14;
  - box at columns 3-28, rows 16-26;
  - items as the original's cursor places;
  - ♪ at row 24, column 25, cell `$440`.
- Objects:

  | Side | Object | Type / frames | Position | Character |
  |---|---|---|---|---|
  | 0 | 0 (coach) | 5 / D0-D1 | (100, 114) | `$0532[0]` |
  | 0 | 10 (captain) | 5 / D2-D3 | (60, 116) | `$0532[10]`, goalkeeper body |
  | 1 | 1 (coach) | 5 / D0-D1 | (100, 114) | `$0532[1]` |
  | 1 | 11 (captain) | 5 / D2-D3 | (60, 116) | `$0532[11]`, goalkeeper body |

  Team `$052C[o & 1]`, kit `$07AC/$07AD` = `$00` / `$3A` (`MenuKits`). Facing 0 (mirrored).
- Animation, t = frames since the side's first frame (D0 at t 1):
  - the coach shows D0 for 9 frames, then D1 for 9;
  - the captain shows D3 for 6 frames from t 33, 45 and 57 of each 62-frame round, D2 otherwise.
  - This matches every change over 2 × 450 frames, on both sides.
- D0 points, D1 shouts with lines, for teams 0 and 1 (PPU pictures of the probe).
- The marker (object 4, type 5 frame 0 / 1 by side) is at (40, 199) on В игру. The frame byte cycles `00`/`7F`, but the picture shows the marker on every frame: no blink.
- The cursor is `$05CA` = 2 (В игру) when each side's menu opens.
- **Client against T358, pixel by pixel** (`locker-00` lines 8..231 against `flow-12-LockerRoom-p0`): 589 pixels differ, all explained:
  - the coach in another animation phase (the flow shot is a later frame);
  - "Информация": enabled in T358, disabled in the client until E18.k;
  - the header ⚽: T358's black pixels, a one-colour glyph in the pack (14 px), known from E18.g.
  - The board, its legs, the half, the box, every item, the marker and ♪ match.
- The first-frame shot (`e14h1-locker-room`, D0 / D2): the figures region (x 40..129, y 56..115) has 0 of 5,400 pixels different.

## Hypotheses / open
- The figures' characters come from the client line-up (positions 0 and 5), read as the hack's `$0532` + object. With the default line-up these are characters 0 and 5, as in the probe. A changed line-up (tactics) was not probed.
- Side 1 (the other team's coach and captain, `locker-54`) was not compared as a picture. It uses the same frames and positions, with team `$052C[1]` and kit `$3A`.
- Whether the hack keeps the cursor after returning from a sub-screen (Тактика, Погода, Музыка) was not probed. The client opens each visit on В игру.
- Overtime halves ("3й тайм") use the same centring rule; not seen in T358.

## Tests
- Client build: 0 errors, 0 warnings.
- `Game.Content.Tests` (T358 | Font | Text | Strings): 25 of 25, 1 min 27 s. The coverage test includes ♪.
- `Test-GodotClient.ps1` on a fresh `--t358` pack in the scratchpad: "LOCKER ROOM ok"; flow ok through 5 locker rooms, Tactics, Forecast, Music and Results.

## Handoff
- The developer's pack needs a rebuild with `--t358` for ♪. Without it the note is blank; the rest needs no rebuild.
- E18.k enables Информация; the colour follows `Enabled` with no further change.
