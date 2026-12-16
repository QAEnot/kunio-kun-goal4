# E27.k Notes

## Finding (confirmed on the T358 image, the developer's pack)
- "Кадр ... $26" in the art editor is T358 player frame `$26` (list index 38): head pieces `$26-$28/$36-$38` (palette 2) and body
  pieces `$99 $9A $A8 $A9 $AA $B9 $BA` at body row 9 (`m / 4`, `PlayerTile`).
- Those body tiles are blank in **all 14 classic teams, outfield and goalkeeper** (0 opaque pixels); every other listed frame has a
  body. The same tile ids are drawn in other rows (`$02 $06 $0A $12 $1E $36 ...`), so the record exists but the hack never stored
  the body graphics of `$26` in its row.
- No player script shows `$26`: none of the movement scripts of 1C:`$8200` (indices 0-$7F, 8 directions, 300 ticks) nor of the
  after-goal table `$9200`. Its neighbour `$27` (same head, body `$9D...`) is used by movement `$06` (`23 27`) and `$9200`/`$3B`.
- `$26` and `$27` form one head group (`HeadGroups`), so the head of `$26` is the head of `$27`.

## Change
- `TeamArtSheet.EditorFrames`: `Frames` without the frames whose body is blank for every classic team (only `$26`); the art editor
  lists these (`ArtEditorView`). The template PNG (v2/v1) is unchanged: same geometry, old templates still import.
- Not done: inventing a body for `$26` (no source data; the game never shows it).

## Tests
- `Game.Content.Tests` "TeamArtSheet": 8/8 (new `EditorFramesLeaveOutTheBodylessFrame`).
