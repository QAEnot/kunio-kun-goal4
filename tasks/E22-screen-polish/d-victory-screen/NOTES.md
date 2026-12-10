# E22.d: notes

## What changed
- `src/Game.Presentation/Modern/T358Players.cs`:
  - `StadiumFrame(ram, o, frame)` picks the T358 player frame of figure o on a stadium sub-screen.
  - `EmitStadium(ram, frame, parts)` builds the T358 parts at the original's OAM place (X − camera $F0, Y $03C2, facing by animation bit 7).
    It uses the character's head and colours.
- `src/Game.Presentation/ClassicPresentation.cs`: on 00/05, 00/08 and 00/0A the frame is drawn without the original's sprites, then
  the T358 figures go over it. This applies only with the stadium art and T358 players present. It also counts the frames of the
  stadium sub-screen. The client needs no change: Wide and Fill take the centre frame, which now holds the figures.
- `tests/Game.Presentation.Tests/T358StadiumTests.cs`: `HalfTimeFigureFramesAreTheHacks` (T358Machine) and `StadiumFiguresTakeTheHacksFrames`
  (unit).
- `tests/Nes.Oracle.Tests/T358StadiumProbe.cs`: `DumpVictory` probe (env KUNIO_T358_VICTORY, KUNIO_T358_WINNER). It plays a goal, pokes the
  clock to 0:03 and logs the hack's objects and the original's RAM on 00/05, 00/08 and 00/0A.
- `research/notes/T358-MATCH.md`: the E22.d paragraph.

## Confirmed
- The hack's RAM on these screens is not the original's (object positions, `$0459` and `$0074` stay 0). Its figures come from its own
  code.
- 00/05 and 00/08 show one figure: a type-4 object (player frames).
  - It shows frame $7F until frame 6.
  - From frame 7 it shows four frames of 9 each: 00/05 $E1 $EC $E2 $EC; 00/08 $EE $EF $EC $ED.
  - Checked frame by frame on 00/08: 400 frames equal.
- The hack's figure on 00/08 stands where the original's object 1 does, within about 5 px.
  - Ours: bounding box x 72-90, y 183-211. The hack: x 67-90, y 182-211 (frames 100/200/300).
  - Captures: `artifacts/t358/dev/e22d/ours/o08-*.png` against `probe4/v08-*.png`.

## Hypotheses
- 00/0A: in three T358Machine runs (the player's side won 1-0) the hack drew no figure and no pan for 778 frames. The E22.b Mednafen run
  (CPU against CPU) showed two figures. What decides this was not traced.
  - We draw the original's two figures (objects 1 and 3, set 7) with T358 frames by pose: 1 standing → $E0, 3 in the air → $E1,
    4 / 5 cheering → $E3 / $EC. The frames were chosen from the sheets and the captures.
- Victory characters: object 1 → the winners' slot 0, object 3 → slot 2. The original takes faces from its own table, and the hack's
  choice is unknown. The kit is the winners' side row.
- On 00/05 our figure appears when the original's does (its animation not $7F), not exactly from the hack's frame 4.

## Tests
- `T358StadiumTests` + `T358PlayersTests` + `ModernViewTests` + `FillCanvasTests`: 30/30 passed (new: half-time figure against T358, 400
  frames; frame choice unit).
- Captures (git-ignored) in `artifacts/t358/dev/e22d/`:
  - `ours/` (our 00/08 and 00/0A with T358 figures);
  - `probe*/` (T358Machine);
  - `client/` after finish.

## Handoff
- E22 has no open cards after this one; no task is ready for claude on the board.
- Open: the crowd tiles (E22.c) and what makes the hack show or hide its 00/0A figures (a trace of its code on 00/0A in a CPU-against-CPU
  run would settle it).
