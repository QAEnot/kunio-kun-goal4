# E25.ae notes

## Files
- `godot/Scripts/Ui/VersusArt.cs`: `Motion` carries a factor per vehicle: the ship 6/5, the jeep and the plane 1/1; the distance after
  t frames is (t + offset) × speed × factor × max(width, 256) / (8 × 256).

## Confirmed
- The ship's front (starting at the window's right edge, E25.ac) reaches the left edge when 0.3 × t × width/256 = width: t ≈ 853, on
  every width; the screen is lit until about frame 896 ($05D2 = $38 × 16, E14.m), 922 steps in all. Not original: the developer's choice.

## Tests
- Client build ok; client smoke by `task.py finish`.
