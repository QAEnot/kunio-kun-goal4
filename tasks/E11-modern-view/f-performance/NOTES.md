# E11.f notes (part 1, the task stays open)

## Files
- `src/Game.Presentation/Modern/FieldLayer.cs`: `Render` decodes each tile row once (8 px) instead of reading
  two CHR bytes per pixel. Goal writes go to the goal's page.
- `src/Game.Presentation/Ppu/ScanlineRenderer.cs`:
  - `SkipOutputLines`: no pixel output or sprite evaluation for lines the client draws from the view; the PPU
    state still advances dot by dot;
  - a frame with rendering off and no raster hook is filled with the backdrop, without the dot loop.
- `src/Game.Presentation/ClassicPresentation.cs`: `ConsoleFieldLines` (off in the client) and `RenderProbe`
  (measurement hook; the presentation may not read a clock).
- `src/Game.Presentation/Port/PpuBus.cs`, `ClassicGoalDisplay.cs`: `NameTableSource.Goal` with the goal's page.
- `src/Game.Presentation/Modern/ModernView.cs`: black ($0F) sides around the HUD and the pillarbox.
- `godot/Scripts/Video/PpuFrameSource.cs`: `ConsoleFieldLines = false` for the modern view.
- `godot/Scripts/Loop/MatchRunner.cs`, `KunioSession.cs`, `RomPicker.cs`: `--smoke-perf` (`KUNIO SMOKE PERF`,
  `KUNIO PERF SLOW` lines).
- `scripts/Test-GodotClient.ps1`: `-Perf` (60 s from power-on with autoplay; fails when a frame's work is
  over 8 ms).
- `tests/Game.Presentation.Tests/Modern/FieldLayerTests.cs`: `GoalGraphicsLandOnTheirGoal`.

## Confirmed findings
- **The developer's screenshot (16:9, square at the penalty-box line) is a footprint, as in the original.**
  07:D7FA puts tile $FF on the map tiles $6C-$7F (line tiles: neither "plain" nor "base" surface) even on a
  dry field (37 footprints in 3000 steps, ground 0, dry). The original draws it the same way (E11.b compares
  footprints, 0 differences). In 16:9 it stays while its column is in the wide view.
- **07:F166 goal graphics** use fixed addresses. `$05F5` bit 7 clear = the right goal (page 3, columns 17-20),
  set = the left goal (page 0, columns 11-14); map: left goal page 0 columns 13-18, right goal page 3 columns 12-19.
  The layer now places them on their goal instead of mapping through the camera window.
- **Cost per console frame** (benchmark, Wide, 2000 steps after warm-up):
  - before: 2.96 ms (field view 1.37, console frame 1.57);
  - after: 1.40 ms (field view 0.51, console frame 0.87).
  A logic step draws its ~3 frames at once: about 4.2 ms per step.
- **Tiered JIT**: the first seconds after new code paths run in tier-0 code, at 32 ms per step instead of 4-7 ms
  (`DOTNET_TieredCompilation=0` in the benchmark: 6-7 ms). `<TieredCompilation>false</TieredCompilation>` in the
  client reaches its runtimeconfig, but the 60 s client run did not improve, so it was not kept.

## Measurements (`-Perf`, headless, 60 s, power-on, autoplay)
| run | mean | max | frames > 8 ms |
|---|---|---|---|
| 16:9 before | 1.31 ms | 43.7 ms | 657 |
| 4:3 before | 1.10 ms | 44.0 ms | 229 |
| 16:9 after | 1.01-1.04 ms | 39-41 ms | 14-17 |

Remaining slow frames:
- classic menu screen loads: 9-28 frames in one step, 16-35 ms ($58 = 1; these menus are replaced by E14);
- the first kickoff setup (00/01): about 41 ms once (first use of code paths);
- 8-33 ms in play about 10 times a minute, some in frames that run no step (`steps=0`), so not only our
  rendering: garbage collection or the engine, not identified.

## Open (next part)
- Spread the frames of one step over the host frames (render lazily on take, or step on a worker thread with a
  measured input delay); find the `steps=0` spikes (GC counters, Godot profiler); measure in a real window.
- The criterion "no frame over 8 ms" is not met yet.

## GC check (2026-11-27)
`--smoke-perf` now reports .NET collections per slow frame (`gc=gen0/gen1/gen2 gcpause=ms`) and per run
(`gcframes`, `gcslow`, `gcpause`, `allocated`).
60 s, 16:9 (`-Screen wide -Perf`): **0 collections in the whole run**, 14 MB allocated in total; mean 1.06 ms,
over 8 ms: 22 frames (histogram 6544,1338,637,17,3,2). **Confirmed: the spikes are not GC.**
Every slow frame in this run had `steps=1 frames=1`: a single logic step (which renders ~3 frames at once, `queued=2`).
In play (`00/02`) the spikes are 8-11 ms, ~13 per minute; the menu loads are 16-41 ms.
Next: split the step's time into Core vs rendering, then spread the step's extra frames over host frames.
