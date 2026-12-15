# E27.i NOTES: custom super ball art in the match

## Colour approach (decision)
The 192 extra colour indices 0x40-0xFF are all taken: 12 rows of 16 for the players (T358 parts use slots 1-15, the original's
2-bit kit parts use slot 0 of rows 0-11, `SpritePalettes.ChrIndex`). So an art in its own RGB colours cannot borrow indices without
breaking a kit. Instead it is an **RGB overlay**: pixels in their own colours, painted after the index → RGB conversion.

Pipeline:
1. `SpriteLayer.Build` (far $01, before 8031): for object 12, when `OwnBallArt.TryLook(StepState.CustomSupers, $050F & $7F, $74+12)`
   finds art, the ball's metasprite is left out and `BallArt` = (x, lifted, the look's pixels). Same anchor as `BallSprite` /
   the editor preview (`ObjectPixel`): row = part Y + 1 + view offset. The shadow stays (its own list entry).
2. `ClassicPresentation.RenderField` → `ViewArt` (view coordinates, cut to the view; classic left-8 mask respected).
3. `ModernView.Art(p, list)` (4:3/16:9 canvases: the field view at (0,0)) and `ModernView.Art(p, cw, ch, list)` (fill canvas: the
   drawn origin as `Compose`, cut to the drawn field; Wide/Classic in a fill canvas: centred like the frame).
4. `PpuFrameSource` carries it per frame (`Frame.Art` → `TakenArt`); `MatchRunner` (fill and not) and `NetMatchRunner.Show` call
   `PaintTakenArt` after `ToRgb`/`FillToRgb`. `ModernView.PaintArt` is the painter.

Art comes from the registry: `SuperBallArt.Build(Content.Teams)` (all registry supers with art, keyed by `CustomSuper.Key`);
the match resolves custom id → super key through its own `SuperTable`, so ids from both teams work.

A look past the art's looks draws nothing (the vanishing ball, as the preview shows it). A custom super without art keeps the
original's ball looks.

## Net picture fix
`NetMatchRunner`'s picture (`PpuFrameSource`) had no team records: its re-run steps used the classic records even for mod teams.
It now gets `Teams.MatchRecords(config, prg, ModTeams…)` as `NetSession` builds the session's, so custom supers run in the picture
as in the session (otherwise ids from $31 would read the ROM tables there).

## Limits (next iterations)
- The art is drawn over everything in the field view (players, goal net): no sprite priority / behind-background bit for RGB art.
- Classic (NES) view without the modern layer: no art (that view has no overlay path), the original's ball.

## Tests
- `OwnBallArtTests` (Game.Presentation.Tests): look resolution (classic id, no table, super without art, look past the art);
  `PaintArt` places; two presentations step the same match, `$050F` poked to $31 (art) or $03 (classic) each step:
  the simulation is unchanged, with art the pictures differ only around the ball's point (where the original's ball was) and the
  overlay is the art block there; fill canvas places inside the drawn column; classic id: identical pictures, no art. Wide and Fill.
  5/5 passed.
- Regression `FillCanvas|BallSprite|HumanMarker|KitTests|FieldReadability|WideView`: 40/40.
- Net smoke (`--smoke-netplay`): the smoke mod now also holds custom super `smoke/comet` with two 3×3 looks in non-NES colours,
  given to the wolves' first player (`WriteSmokeMod(dir, ownSuper: true)`); the line got
  `own-super=ok smoke/comet $31 art 9 px`, hashes equal across host and both clients.
