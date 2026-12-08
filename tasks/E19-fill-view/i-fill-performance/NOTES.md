# E19.i notes: frame time of the fill views

## Files
- `godot/Scripts/Loop/MatchRunner.cs`:
  - `FillToRgb`: under Fill only the drawn rectangle (`TakenContent`) is converted to RGB, through a 256-entry colour
    table (NES colours; from index 64 the frame's extra colours, as `NesPalette.ToRgb`). The frame outside it is cleared.
    This replaces "convert the whole canvas, then clear the frame" (E19.g `PaintFrame`).
  - `KUNIO SMOKE PERF` has two new fields: `upload=mean/max` (RGB, frame, `Image.SetData`, texture update) and
    `wait=mean/max` (main thread blocked on the step worker). `KUNIO PERF SLOW` has `upload=`.
- `scripts/Test-GodotClient.ps1`: `-Window WxH` with `-Screen fill` gives one window size (for `-Perf`) instead of
  the three-size resize check.

## Confirmed findings
- **Rendering 640 × 256 on the worker is not the problem.** Mean `wait` is 0.43-0.47 ms for Fill against 0.36-0.37
  for 16:9. The worker's max is 5.7-5.9 ms against 3.8-4.4.
- **The cost grew with the canvas, on the main thread.** Before the fix, `upload` was 0.76 ms mean (max 3.5) at
  800 × 600 (480 000 px) against 0.14 ms at 416 × 234.
- **After the fix,** `upload` is 0.37 ms at 800 × 600, 0.13 at 1920 × 1080 (480 × 270) and 0.16 at 5120 × 1440
  (854 × 240). What remains is mostly `SetData` and the texture upload of the whole canvas.
- **The picture is unchanged.** A temporary in-client check compared the old and new RGB inside the drawn rectangle
  in every frame of a smoke run: 0 differences. Both paths give `nonblack=112813` for the same run.
  The 112934 in E19.g's notes came from another run: the final frame differs between runs, not the conversion.

## Measurements (`-Perf`, headless, 60 s, power-on, autoplay, 8552 host frames each)
| run | mean | max | frames 4-8 ms | > 8 ms | upload mean | wait mean |
|---|---|---|---|---|---|---|
| 16:9 | 0.69-0.73 ms | 4.6-5.3 ms | 3-32 | 0 | 0.13-0.14 | 0.36-0.37 |
| Fill 1920×1080 (480×270), before | 0.88 ms | 8.4 ms (menu 01/03) | 319 | 1 | – | – |
| Fill 5120×1440 (854×240), before | 0.96 ms | 6.8 ms | 693 | 0 | – | – |
| Fill 800×600, before | 1.41-1.47 ms | 7.0-8.2 ms | 814-845 | 0-1 | 0.76 | 0.43 |
| Fill 1920×1080, after | 0.78 ms | 6.7 ms | 132 | 0 | 0.13 | 0.43 |
| Fill 5120×1440, after | 0.84 ms | 7.2 ms | 308 | 0 | 0.16 | 0.47 |
| Fill 800×600, after | 1.04 ms | 8.0 ms | 759 | 0 | 0.37 | 0.43 |

- All runs had weather: rain (2) in about 2170 host frames and rain/snow (4) in about 1298.
- `KUNIO SMOKE WORKER OK` in every run.
- 16:9 did not regress: its path changed only by the timers.
- Single runs vary (E11.f: compare same-day runs only).

## Tests
- `./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay -Screen fill`:
  - `KUNIO SMOKE OK`, `VIDEO ok`;
  - canvases 480x270, 854x240, 427x342;
  - `nonblack=112813`.
- The `-Perf` runs above.

## Hypotheses / open
- **800 × 600 (k = 1, the largest canvases) is at the edge.** Its max is 8.0 ms and it has 759 frames of 4-8 ms.
  Next step if needed: a texture of the drawn rectangle only, with the frame as its own node drawn once. That would
  also suit E19.h. Not needed for the 8 ms criterion today.
- Not measured: a real window (GPU texture upload), a 2-core PC, the release export, tornado. The same gaps as E11.f.

## Handoff
- E19.h: the frame is cleared in `MatchRunner.FillToRgb`. Drawing art per frame there adds to `upload`; a separate
  node drawn once is cheaper.
