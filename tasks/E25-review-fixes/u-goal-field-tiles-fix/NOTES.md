# E25.u notes

## Evidence
- The developer's screenshot (2026-12-15): a network match, 16:9 view, T358 stadium art, the kickoff after a goal (3-0): about a
  console window (32 columns) of the left field shows the stadium screen's tiles (stands, crowd); RTT 40, 27 frames dropped.
- Mechanism: the stadium screen's name-table writes land in the field layer's 32-column window at the camera (`FieldLayer.Write`,
  "any other write"); only the full upload of the field (07:E3D9, `FieldLayer.Load`) clears them. The network picture
  (`NetMatchRunner.DrawNewSteps`) drew at most the 4 newest new steps a frame and never ran the rest, nor a rollback's
  re-simulations, so a skipped upload step left the stands on the field until the columns left the view.
- Probe (`GoalFieldTilesTests`, opt-in `KUNIO_SLOW_PROBES=1`, 82 s; seed 7, teams 3/5, wide view): goal at step 1149, the field is
  built again at step 1195 only. Skipping a 3-step window over it leaves 124-160 field tiles and 1767 VRAM bytes off the true run 400
  steps later; drawing it on wrong pads changes nothing (the upload does not depend on the pads); running it quietly: 0 / 0.
  (E25.t's stride-20 windows missed step 1195: that survey's "rejected" was wrong.)

## Fix
- `ClassicPresentation.Quiet`: a step without pixels, frames or render probes (the field layer's view still moves: EnterView).
- `PpuFrameSource.StepQuietly`: such a step without the APU (the queue, carried writes and the APU shadow stay; `AudioRollback.Correct`
  still sets the synth before each drawn step).
- `NetMatchRunner.DrawNewSteps`: takes every step the session ran since the last frame; all but the newest drawn ones (at most 4
  new steps) run quietly first, in the session's order. Counted in `_quietSteps`.

## Tests
- `GoalFieldTiles` (opt-in): asserts quiet = true run at every window, and skipped ≠ (the bug). Presentation tests unchanged
  (Quiet defaults off). Client builds; smoke by `finish`.

## Hypotheses / open
- Cost: a quiet step is the logic and NMI work without rendering; a rollback re-runs its depth (≈2 steps at RTT 117) quietly. Not
  measured in the client yet.
- Why the picture fell 5+ steps behind right after the goal is not measured (the screen changes are heavy frames; the status line
  showed 27 dropped frames).
