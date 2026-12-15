# E27.j Notes

## Change
- `godot/Scripts/TeamEditor/ShotPreviewView.cs` `DrawCell`: the kicker cell is drawn mirrored in X around the anchor (pixel offset
  u -> -u-1, the match's rule for a piece at -dx-8 with the tile flipped), so the kicker faces the goal on the right in the top and
  side views.

## Evidence
- Movie Maker capture of the supers tab (Brazil, $1D) before the change: the face looks left, away from the goal and the ball's
  flight; after it: towards the goal.
- Core: `ShotPreview` writes `$04A3` = `$80` for facing left; `T358Players.Emit` mirrors the pieces when `$04A3 & $80` is clear
  (facing right). So the stored records face left; `research/notes/T358-SPRITES.md` said "facing right": corrected.

## Not changed
- The roster view (neutral pose) and the art sheets show the records as stored (facing left), as the template is drawn.
- The ball's own looks keep their mirrored flag (exported per look).

## Tests
- Client build clean; capture checked by eye (frames 0-30).
