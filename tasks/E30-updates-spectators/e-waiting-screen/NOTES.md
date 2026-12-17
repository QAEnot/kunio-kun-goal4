# E30.e notes: the animated waiting screen

## Files
- `src/Game.Presentation/Modern/WaitingLayout.cs` (new): `PixelBox`, `WaitingFigure`, `WaitingLine`, `WaitingLayout` (engine free,
  integer only: placement, mirroring, balanced word wrap, the frames of E18.j, progress text in MiB), `WaitingBall` (the match's ball
  rolling in place over `BallSprite`).
- `godot/Scripts/Ui/Screens/WaitingScreen.cs` (new): the `UiScreen` (figures as hack menu objects, `Facing` on the right; the ball's
  pixels into the canvas; text; `Progress` line; `Message` override; nothing to steer).
- `godot/Scripts/Ui/Screens/WaitingView.cs` (new): the `UiScreenView`, created from code like the lobby's views: `Left`/`Right`
  (`LockerFigures`) or `Config`, `Message`, `Progress` (settable any time), `WaitingView.Figures(config, team, kit)`; 60 fps frames;
  pads not read.
- `godot/Scripts/Ui/Screens/LockerRoomScreen.cs`: the figures' frames and points now come from `WaitingLayout` (same values).
- `tests/Game.Presentation.Tests/Modern/WaitingScreenTests.cs` (new).

## Layout (confirmed by the tests)
- Top to bottom: the text (lines 10 px apart), 12 px, the band of sprites, 8 px, the progress line; the block centred on the canvas.
  So every text line lies above every sprite, whatever its width; the lines are centred with a 16 px margin.
- Figures at the locker room's points (E18.j: coach (100, 107), captain (60, 109) on the 256 px canvas); on a wider canvas they keep
  their distance from the centre; the right side at `width − x`, drawn `Facing` (= the left side mirrored, checked pixel by pixel:
  `MenuSprites` puts a non-facing piece at x − dx − 8, a facing one at x + dx).
- The ball centred horizontally, centred vertically in the figures' band.
- Wrapping: the fewest lines that fit, then balanced (the narrowest width keeping that count). RU 2 lines («Команды в раздевалках» /
  «делают что то важное»), EN 3 lines at 4:3, 1 line each at 16:9 (416 × 234).
- Pixel check with the real T358 figures (frames D0-D3 over a whole 62-frame round) and the real ball (4 frames), RU and EN, 256 × 224
  and 416 × 234: no glyph pixel on a sprite pixel; the progress line under all sprites. Pictures:
  `KUNIO_WAITING_PNG=<dir>` makes the test save `waiting-<w>x<h>-<lang>.png` (looked at: figures left and mirrored right, ball between
  the coaches, text above, progress below).

## The ball (evidence)
- Animation bytes 0-3 as 06:9642 steps `$94` (bit 7 = moving right, not mirrored); one step every 06:96D9 = 5 frames (the slowest roll,
  last entry of 06:96D5 `01 02 03 04 05`, thresholds 06:96D0 `04 03 02 01 00`); sprite set 00:BDD5 = 1 (kickoff); CHR bank per frame
  from `ClassicSpriteBanks.SelectBallBank` (dry weather). Test `BallSpinsInPlaceWithTheMatchsFrames`: period 5, every frame drawn,
  frames differ.
- Without the ROM (`KunioSession.Prg` null) the font's ⚽ stands in; without the T358 image there are no figures (text and ball only).

## Hypotheses / not verified
- The in-client look (Godot) is not screenshotted: no hook opens the view yet (see Handoff). The canvas is the menus' 256 × 224 at both
  aspect ratios (16:9 adds bars, as every menu); the 416 × 234 layout is tested for a future wide canvas.
- The spin speed (the slowest roll) is a choice among the ROM's periods, not the developer's; easy to change (`WaitingBall.Period`).

## Tests
`python scripts/task.py test Game.Presentation.Tests "WaitingScreen"`: 12 total, 12 passed (with the ROM and the T358 image local).
`dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors.

## Handoff (outside this card's scope)
1. `data/text/ru.json`, `data/text/en.json`: add `wait.locker` («Команды в раздевалках делают что то важное» / "The teams are doing
   something important in the locker rooms") and `wait.progress` («Загрузка {0} / {1} МБ» / "Loading {0} / {1} MB"). Until then the
   screen uses the same texts from `WaitingLayout.DefaultMessage/DefaultProgress`.
2. Hooks in `godot/Scripts/Net/` (a new leaf, e.g. E30.l): show `new WaitingView { Left = WaitingView.Figures(config, host, lobby.Pick(host)),
   Right = …(host ^ 1, lobby.Pick(host ^ 1)) }` instead of the read-only screens for
   - a non-captain in the lobby's team select (`NetTeamSelectView`, `UseNet(-1, …)`) and locker room (`NetLockerView`, `!_captain`:
     today `net.locker_watch` «Ждём капитанов»);
   - a held half break for non-captains (`NetMatchRunner` creates `NetLockerView { InBreak = true }`), and the wait for the start;
   - mod downloads (E7.w ModChunk) and E30.h: set `WaitingView.Progress = (done, total)` and `Message`.
