# E25.af notes

## Files
- `godot/Scripts/Ui/VersusArt.cs`: `Draw(..., vehicle: false)` leaves the vehicle out; `DrawVehicle` draws the last `Draw`'s frame at
  its light.
- `godot/Scripts/Loop/MatchRunner.cs`: the vehicle is drawn after `Backdrop.FillPillarbox`.
- `docs/DECISIONS.md`: the vehicle decisions (E25.f, E25.ac, E25.ad, E25.ae) in one line under "Game flow, modes, UI".

## Confirmed
- Cause: `FillPillarbox` paints the bars beside the 256-px picture (16:9, fill) in the picture's edge colour after the art was drawn,
  so the vehicle showed only inside the 4:3 part. The weather smoke's shot (RomPicker) does not fill the bars: it showed the vehicle.
- The bars' colour is now taken without the vehicle on the picture's edge columns.

## Vehicle decisions in one place (E25.ac-ae)
- E25.ac: the vehicle is drawn whole (band from its top piece) and enters with its front at the window's right edge.
- E25.ad: speed × width / 256 (the original's on 4:3).
- E25.ae: the ship × 6/5 (ours): its front at the left edge at about frame 853 of 922.

## Tests
- Client build ok; client smoke by `task.py finish`.
