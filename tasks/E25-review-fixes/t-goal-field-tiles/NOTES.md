# E25.t notes (survey; the fix moves to E25.u)

## Hypothesis checked
The network picture (`PpuFrameSource` in `NetMatchRunner`) keeps its own VRAM and field layer; it loads only the session's RAM
before each drawn step. A step drawn on a mispredicted input (a rollback corrects the session, not what the picture already ran)
or a step it skips (at most 4 new steps a frame) leaves the presentation as that run left it. After a goal the game reloads the
field, so a lost or wrong upload would leave stadium tiles on the field.

## Probe
`tests/Game.Presentation.Tests/GoalFieldTilesTests.cs` (opt-in: `KUNIO_SLOW_PROBES=1`, 3.7 min): a match (seed 7, teams 3/5,
humans 1/1, random pads, wide view, field layer, no stadium art) to its goal at step 1149; a reference presentation draws every step;
for 13 points from goal−10 to goal+250 (stride 20) a second one draws 3 steps on wrong pads (then loads the true state, as the net
picture) or skips them.
- The reference has 0 field tiles off the map 400 steps after the goal.
- 0 of 13 mispredicted redraws and 0 of 13 skipped ones differ (VRAM and field layer) from the reference at goal+400.

So the net picture's missing correction is not the cause in this case. Not covered: T358 stadium art (the skin switches the renderer;
not available to the tests), rain/footprints and puddles, the fill view, goals near the field edges, deeper rollbacks, held breaks.

## Next
E25.u (blocked): needs the developer's screenshot and conditions (offline or network, view, weather, stadium art, which goal).
