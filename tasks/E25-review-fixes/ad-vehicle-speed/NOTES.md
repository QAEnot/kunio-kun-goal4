# E25.ad notes

## Files
- `godot/Scripts/Ui/VersusArt.cs`: the distance after t frames is (t + offset) × speed × max(width, 256) / (8 × 256): the original's
  on 4:3 (256 px), × 416/256 on 16:9.

## Confirmed
- Over the versus screen's 922 steps (E14.m) the ship moves 230 px on 256 px (its front stops 26 px from the left edge), 374 px on
  416 px (42 px from it): the same share of the window. The jeep and the plane cross and leave on both.

## Tests
- Client build ok; client smoke by `task.py finish`.
