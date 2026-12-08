# E18.g notes: main menu as T358 02/81

## Files
- `godot/Scripts/Ui/Screens/MainMenuScreen.cs`:
  - Rows, headers and values sit on T358's tiles. The positions come from the bg cells of `menus-03-0281-next.txt`: client y = 8 × row − 8, x = 8 × column.
  - Team, select and host rows are now `UiOptionGrid`s with fixed columns, so "CPU" sits at x 208 as in T358. The labels "Команда1" / "Команда2" are separate `UiLabel`s.
  - Every value is white (`Bright`); the marker shows the choice of the focused row.
  - New element `Mascot`: the boy (type 0, frame 0, team 0, character 0, kit `$00`) and the ball (type 1, frame 0), both as `UiObject`s.
  - New element `VersionBox`: a black line, a 2-px white band, a black line, and the text centred on a tile.
- `godot/Scripts/Ui/UiElements.cs`:
  - `UiHeader.X`: a left edge instead of centring. T358 starts the text on a tile.
  - `UiOptionRow.Bright` and `UiOptionGrid.Bright`: every value white.
  - `UiToggle`: the leading "+" stays white while enabled, as in T358.
- `godot/Scripts/Ui/MenuSprites.cs`: slots 12-15 now follow the piece's palette row & 3 (`$1F`-`$22`, `$23`-`$26`, `$27`-`$2A`, `$2B $2C $2E $2F`). Before, every piece took `$23`-`$26`. The marker (row 2) is unchanged on screen.
- `src/Game.Core/Sprites/T358SpriteImage.cs`:
  - Bank `$25` added to `OptionalPrgBanks`, plus `BallType` and `MenuBallFrames` (`$55`).
  - `ObjectFrame`/`ObjectTile` handle the ball. New member `HasMenuBall`. `Build` adds the ball's CHR units.
- `tests/Nes.Oracle.Tests/T358SpriteImageTests.cs`: `MenuObjectsMatchTheUploader` also checks the ball's uploaded tiles (kind "ball") and its OAM placement ("placed 1"), and asserts `HasMenuBall`.
- `data/text/ru.json` and `data/text/en.json`:
  - RU: "Команда{0}" with no space, "РК:Турнирные", "РК:Тренировка" (developer, 2026-12-07). These texts also change the mode line of team select.
  - New key `menu.version` in both: "★★★ Версия T358 ★★★" / "★★★ T358 VERSION ★★★".
- `research/notes/T358-SPRITES.md`: new section "Main menu objects and the ball (E18.g)".

## Confirmed
- Object positions are X `$78A0 + object` and Y `$7900 + object`. On 02/81:
  - the boy, object 0, is at (128, 172);
  - the marker, object 2, is at (96, 39);
  - the ball, object 12, is at (140, 173).
- The client's object y is the hack's y − 7 (see T358-SPRITES.md).
- The ball:
  - Records are in bank `$25` below frame `$55`.
  - Tiles: R0 = (m & `$F0`) / 4 for tiles below `$80`, R1 = R0 + 2 for the rest, nibble 1. The uploader test passes with the ball.
  - Frame 0 colours are `$1F`-`$22` (row 0). They equal the stage table's first four colours.
- **Client against T358, pixel by pixel** (`menus-03-0281-next` lines 8..231 against `flow-00-MainMenu-p0`):
  - 69 of 57,344 pixels differ, all in font glyphs:
    - the header ⚽: T358's tile has black pixels inside the ball, the pack's glyph is one colour (4 × 14 px);
    - the ":" of "РК:" (8 px);
    - one pixel in "(00-00)".
  - The boy, the ball, the marker, the box and every text position match exactly.

## Hypotheses / open
- Every value is white, as in T358, so an unfocused row does not show its choice. T358 behaves the same way.
- The toggles: T358's capture shows them off (teal, white "+"). Whether T358 shows them all white when on was not captured; the client makes the whole text white when on.
- The ⚽ black pixels need a two-colour glyph in the font (E15.b, `T358Font`): a common-look follow-up, not this leaf.
- Ball frames from `$10` (match effects) need banks `$30`-`$33`. The menus do not use them.

## Tests
- `T358SpriteImageTests`: 7 of 7. The longest are Emblems 5 min 38 s, Presentation colours 3 min 45 s, the script frames 2 × 3 min 9 s, the uploader with the ball 1 min 42 s. They run in parallel, about 6 min in all.
- `Game.Content.Tests` (filter T358 | Text | Strings): 15 of 15, 1 min 28 s.
- `Game.Presentation.Tests` (filter T358): 1 of 1.
- Client build: 0 errors, 0 warnings.
- `Test-GodotClient.ps1` on a fresh `--t358` pack in the scratchpad: main menu ok, flow through all screens, 21 flow shots.

## Handoff
- The developer's pack must be rebuilt with `--t358` (bank `$25` and the ball's CHR). With an older image the boy is drawn without the ball.
- The team select (E18.h) can use the same `Mascot` pattern: type-0 players and the type-1 ball are drawn now.
