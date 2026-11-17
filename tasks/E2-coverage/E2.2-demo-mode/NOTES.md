# E2.2 outcome ? 2026-11-17

## Files changed

- `research/notes/DEMO_MODE.md`: ROM-backed entry/gate/exit map, shared flag
  semantics, MVP decision, dynamic evidence and unresolved questions.
- `tasks/E2-coverage/E2.2-demo-mode/probe_demo.lua`: read-only headless Mesen
  probe, neutral or Start-to-exit scenario, bounded run and private log output.
- This task's `TASK.md`: survey complete, owner cleared.

## Confirmed findings

- Title attract initialisation is `02:ABFE`, selected by screen-1 sub-screen 4.
- Negative `$058B` gates `07:C4DB` before the normal match dispatch; it is not
  a separate physics simulation. The timer decrements low byte first, then
  high only when low becomes zero (768 calls from `(0,3)`).
- Timeout returns to screen 1/sub 5; Start/Select mask returns to screen 1/sub 8.
  The exit waits for the NMI-driven fade, discards the caller's return address,
  and does not clear `$058B` itself.
- `$058B` also controls title-scene sound suppression; it is not just
  a demo boolean. An indirect clear in `02:AE49` writes it during title setup.

## MVP decision

No title attract demo is needed for E3's explicit match-options startup or
E4's four-pad offline client. No mandatory porting leaves are added. Demo
support is still absent in Core and must retain its explicit failure until
implemented. Optional follow-up decomposition is described in `DEMO_MODE.md`.

## Verification

- ROM SHA-256 before/after remained
  `39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.
- Direct ROM disassembly/pointer reads confirm the cited gates, dispatcher,
  initialisation, indirect clear and sound mask; annotated listings were absent.
- Pinned Mesen `2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1` cold boot:
  neutral and Start probes both exit 0. Neutral: demo frame 1683, 768 gates,
  return screen 1/sub 5 frame 4297. Start: 8 gates, press frame 1709, return
  screen 1/sub 8 frame 1720, unchanged timer `(249,3)`.
- Private logs: `research/traces/demo-mode/{neutral,start}.log` plus wrappers
  and stdout/stderr. The probe's two end-state/count assertions passed.
- Release sound-gating ROM regressions: 2 passed, 28,400 calls total
  (16,000 ordinary IDs + 12,400 silence/command IDs), no skips.
- Expanded `MesenMatchStepTests` run includes a pre-existing headless failure
  at step 1539, `$8C9D` ball movement `$0F` not ported. The task is docs/probe
  only and does not change this path. The missing ball handler was already
  present as unrelated untracked work in the main checkout, not in this branch.
  All other 4 tests passed in that run. The coordinator then supplied the
  E1.5.a infrastructure commit `a0e0712`, which moves this expected frontier
  failure into the explicit `KUNIO_RUN_FULL=1` suite; it was fast-forwarded
  before the final green regression run. Final Release run: 6 passed /
  0 failed / 0 skipped (4 recorded-step tests + 2 sound-gating tests).
- `python scripts/tasks.py --check` and `git diff --check`: passed.

## Hypotheses / limits

Frame counts depend on portable settings and are not NTSC timing guarantees.
Select, repeated attract cycles and whole-demo autonomous Core parity remain
unverified. Mesen startup reports uninitialised reads; no whole-boot
power-on determinism claim is made. Write-callback PC is not the store PC.

## Handoff

The integrator should preserve the private `research/traces/demo-mode/` logs
from this worktree into the main checkout if needed after worktree removal.
No ROM/RAM/assets are committed. The baseline missing `$0F` handler belongs to
E1.3.b / the headless runner's frontier work, outside this task's write scope.
Recommended next E2 task: E2.1.a once E3.1.b is integrated.
