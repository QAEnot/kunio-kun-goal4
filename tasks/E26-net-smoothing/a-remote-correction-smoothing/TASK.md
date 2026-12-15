---
id: E26.a
title: Smooth remote-object corrections after a rollback (drawing only)
status: deferred
estimate: 120m
depends: E25.o
scope: godot/Scripts/Net/; godot/Scripts/Video/; tests/Game.Net.Tests/Simulation/NetplayStressTests.cs; docs/NETPLAY.md; tasks/E26-net-smoothing/a-remote-correction-smoothing/
owner:
needs:
---

# E26.a Smooth remote-object corrections after a rollback (drawing only)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
After a rollback moves an object that was already shown, its sprite slides to the corrected place over 3-4 NES
frames instead of jumping. The simulation, hashes and replays stay untouched: only the drawn offset changes.

## Context
Measured in E25.l-o (`tasks/E25-review-fixes/l-net-stress/NOTES.md` .. `o-half-step-resend/NOTES.md`): at RTT 117
with loss, 12 humans, 55-60% of shown steps move an object after a rollback, 38-52 jumps over 8 px per 100 s.
Rollback depth 2.2-2.4 steps. The network cannot remove the remaining part (remote input is later than display).

## Read first
- `godot/Scripts/Net/NetMatchRunner.cs` — DrawNewSteps, the display queue.
- `godot/Scripts/Video/PpuFrameSource.cs` — how console frames (OAM) are queued.
- `tests/Game.Net.Tests/Simulation/NetplayStressTests.cs` — the Host model and the jump metrics.

## Steps
1. Survey: where the drawn OAM of an object can be offset per object (objects 0-12, X $0314/$0327, Y $034D/$0360)
   without touching Game.Core; write the plan in NOTES.md first.
2. Keep the last shown position per object; when a new frame after a rollback differs by 1..24 px, draw the
   difference decaying to 0 over 3-4 frames; bigger jumps (kick-off, throw-in placement) snap.
3. Extend the stress stand with a "drawn jump" metric and compare before/after.

## Do not
- Do not change Game.Core, Game.Net or the confirmed state; the offset is presentation only.
- Do not smooth the local player's own object (its input is never late).

## Verify
`python scripts/task.py test Game.Net.Tests "NetplayStress"`; manual: two clients at RTT 120 via a lag tool.

## Done when
- [ ] Drawn jumps over 8 px at RTT 117 with loss drop well below 38-52 per 100 s; no desync.
- [ ] `NOTES.md` written; NETPLAY.md §7 mentions the smoothing.
- [ ] `status: done`, owner cleared, committed with `E26.a: …`.
