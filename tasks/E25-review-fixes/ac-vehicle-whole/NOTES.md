# E25.ac notes

## Files
- `godot/Scripts/Ui/VersusArt.cs`: `Create` measures the vehicle's three frames (pieces placed mirrored, x − Dx − 8, y + Dy); the band
  starts at the top piece's row; the anchor starts at width − left (the front edge on the window's right edge) and wraps once the
  vehicle is wholly past the left edge (span = window + vehicle width + 1). Speeds, frames and the 256-px picture unchanged.

## Confirmed (scratch probe of the classic pack's t358-sprites.bin)
| Frames | x from the anchor | y from the anchor |
|---|---|---|
| $0C-$0E ship | −56 .. +24 | −48 .. +8 |
| $0F-$11 jeep | −72 .. +32 | −40 .. 0 |
| $12-$14 plane | −72 .. +24 | −48 .. 0 |

- Cause: E25.f's band began at y 184 (VehicleY − 16) while the vehicle reaches y 153, and the anchor began at width − 2, so 56-72 px
  of the vehicle were already inside the window on the first frame.

## Note
- The original's versus screen is short for the ship (¼ px a frame): it enters from the edge and does not cross a wide window before
  the match starts; the plane (½ px) gets furthest.

## Tests
- Client build ok; client smoke by `task.py finish` (the weather smoke draws the art at step 120: `e14m-versus.png`).
