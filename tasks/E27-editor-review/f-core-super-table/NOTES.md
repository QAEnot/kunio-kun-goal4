# E27.f notes

## Developer's answers (2026-12-15, after E27.e)
- Vanishing ball ($19, $05: frame $45 blank) is the super's look: the preview shows it as the timeline says.
- Phases: arbitrary within the available movements; split the base subtypes into parts so any path from the kick to the goal can be
  composed. → format 2 rewritten (CONTENT_PACKS §3.6): `class` replaced by parts.
- Colours beyond the NES palette: indexed PNG with indices 1-252 (own RGB).
- 6 phases enough for now. Existing sounds may be used (phase `sound`, step `sound`, `startSound`). Keeper knock-down not asked: not offered.

## Files
- `src/Game.Core/Shots/CustomSuper.cs` (new): `SuperPhase` (parts), `SuperStep`, `CustomSuper`, `SuperTable` (ids from $31, rows,
  `ForTeams`, `IdOf`, `Find`), script bytes from steps (`$F1`, steps, `$FE`/`$FC`/hold/`$FF`).
- `ClassicShot.cs`: `ChooseSuper` takes `TeamRecord.MatchSuperId`; `Aim` adds the phase's offset to the target before 07:F691 (`$051B-E`
  keep the goal); `SuperPhysics` subtype/speed/lift/timer/gravity/start sound from the custom row; `NextSuper` the row's next;
  `Animate` runs the row's script; clamp skipped for an unclamped row. Classic ids: same reads, same order.
- `ClassicAnimationScript.cs`: interpreter loop over a source (ROM pointer or bytes); `Run(ram, x, byte[] script, rom, end)`.
- `TeamRecord.cs`: `CustomSuper(row)`, `SetCustomSuper`, `MatchSuperId`; `SetSuper` clears a custom super; `Canonical` appends custom
  supers only when present (classic hashes unchanged); `Clone` copies them.
- `ClassicStepState` (ClassicPadPoll.cs): `Teams` setter builds `CustomSupers` (a setting, not in snapshots).
- `ShotPreview.cs`: `Run(rom, rule, CustomSuper, ...)`, `Run(..., SuperTable customs)`, `Link(rom, rule, id, customs)`.
- Docs: CONTENT_PACKS §3.6 (parts table), SHOT_DATA §7, DECISIONS line.

## Findings (confirmed in code and by tests)
- `$04C9` (shot timer) = `$04BD`+12, the ball's gravity hold: during a timed link the ball keeps its vertical speed (straight line);
  gravity acts after the timer. So "lift" is a climb rate, and gravity matters in landing phases (subtype 9 hops).
- Subtype reads besides physics: `!= 0`, `== 3` (clamp), `>= 4` (duel class 2) only.
- The kick's 2 extra integrations take 2 frames of the first link's timer.
- Original scripts often end a link with `$FF` (Brazil's $27 after 4 frames): `after: "next"` reproduces it.

## Tests
- `CustomSuperTests` 4/4: Brazil's $1D as parts runs frame for frame (X, Y, Z, ball frame) as the original; each part (stand, flat,
  climb, gravity hop, aim zigzag, clamp); frames loop/hold/next and script bytes; id allocation, sharing, overflow, bad next.
- Regression `Shot|Super|TeamRecord|RomMechanics|BallAnimation|MesenMatchStep|HeadlessMatchRun|AnimationScript|BallContact`: 66 passed,
  1 skipped, 1 failed: `HumanControlTests.ClassicSnapshotAndHashUnchanged` — **pre-existing**, fails the same way on main 94ebfc4
  (hash 4461289058155146491 instead of 0x6FA0254A48AB34B7); not caused by this task.
