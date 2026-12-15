# E25.f notes

## Files
- `godot/Scripts/Ui/VersusArt.cs`: the vehicle is drawn over the whole window width (a band of rows from y 184),
  starting at x = width − 2 (the original's 254 on 256 px) and wrapping over width + 32, at the art's light; no byte wrap.

## Confirmed
- The cause: the vehicle moved inside the centred 256-px picture with `& 0xFF` and `MenuSprites.WrapX`, so on a wide
  window it started in the middle and its wrapped part showed on the far side.

## Tests
- Client build ok; client smoke by `task.py finish` (the weather smoke draws the art).
