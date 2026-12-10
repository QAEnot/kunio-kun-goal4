# E7.r notes

## Files
- `godot/Scripts/TeamEditor/AnimationView.cs` (new): beside the graphics canvas: every movement index $00-$5C whose T358 script
  (1C:$8200, `PlayerScript`) shows only frames with a record (the state list: "$NN · frames: n", ↻ = direction variants), direction
  0-7, the goalkeeper's body, play / pause / step at 60 frames a second by the interpreter's step and timer (`T358SpriteImage.Tick`),
  "Edit this frame" opens the frame in the canvas. Drawn with the team's art and the default kit, live while drawing.
- `ArtEditorView`: `ShowFrame`, `Image`, `Body`, `Animations`; `TeamArtSheet.Layout(..., keeper)`.
- `RomPicker` smoke TEAM EDITOR: at least 20 states, each with frames; the count is printed.
- `data/text/*.json`: `editor.anim.*`.

## Decisions
- States are named by their movement index: the original's movement handlers have no names yet (research notes name a few by number
  only); naming them is a later survey.
- Effects of the script commands (F0-F2, FA/FB: sounds, moves) are skipped, as `Tick` does.

## Checked
- Editor frame: demo team "Волки", state $01 animating, frame $00 in the canvas. Smoke run at finish (developer: E7.r smoke only).
