# Ground movement: idle, move, release, stop — 2026-11-12

## Scope and confirmed implementation

B2 ports the complete normal movement handlers `06:80FA` (movement `$01`)
and `06:83F3` (`$20`) in their original call order. `ClassicGroundMovement`
connects the B1 transition helpers and planar motion to:

| Module | Original entry points and behavior |
| --- | --- |
| `ClassicFieldMotion` | `B7BA/B8AC` trapezoid boundaries, `9F9B` ball-relative height, `07:CDCB` gravity/vertical preparation, `9D29` animation flip |
| `ClassicTerrain` | `A021`, `07:E6F0`, `07:D7F3`, `07:CD2F`: surface lookup, footprints, landing and wet-surface rollback |
| `ClassicPlayerAnimation` | `A1F7` subtype selection; `A5A7 -> 07:CEBD` idle/move animation streams |

Idle initializes through `9927/9B34`, selects subtype/facing and applies
`9A7A` friction. Move initializes through `9927`, selects subtype/angle,
then calls `994C/9CF8`. Both continue with surface lookup, height preparation,
`9B95` integration, height attachment, landing, boundary calculation/application,
animation and flip. Original byte overflow and operation order are retained.
Boundary application preserves fractional coordinates and velocities.

Surface lookup follows the original indirect tile pointers and bank selected
by `$05F3`; tables and map bytes come from the user's ROM or current RAM.
No extracted ROM data is embedded. `$0130..$013C` are surface data inside the
CPU stack page: tests compare these explicitly even though stack writes are
otherwise excluded.

The animation port handles durations, subtype indirection `$FD`, loop `$FE`
and finish `$FF` for the normal `$01/$20` streams. It preserves the separate
byte wrapping of pointer offsets and the strict `timer > duration` advance.
It throws for unsupported script commands rather than ignoring their effects.
This is not a general animation/audio interpreter.

## Controlled Mesen recordings

The A5 state starts in movement `$8A`, which blocks early requests. The new
preparation option `waitForIdle=true` supplies neutral input after frame 3482
and waits for initialized idle `$81`, zero input and zero planar velocity.
The resulting common state is at frame **3522**, mode `$81`, screen 0, P1
object 0 and P2 keeper 10. ROM and RAM are not patched.

Two 72-frame captures use P1: `field-right-release` and
`field-up-right-release`. The first two logical steps are neutral; direction
is held until logical step 10, then released. Scheduling comes from the
original emulator, not an assumed 60 simulation steps per second.

`MesenControlledMovementTests` retains the P1 coordinate, velocity, gravity,
action/movement/state, angle/facing, animation, surface and pad-gesture bytes
across calls. It executes input routing, pending-action transition, its own
handler selection, the complete handler and the later state update. Other
RAM bytes and the call schedule are recorded external match context. Owned
bytes are compared at every selected return and never replaced from the
trace; any unexplained external write fails the check.

| Capture | Verified persistent calls | Complete movement steps |
| --- | --- | --- |
| Right, release | 75 | 19 |
| Up-right, release | 71 | 18 |

Both prove `$01 -> $20 -> $01`, nonzero velocity/displacement during input,
and at least three final idle steps with zero planar velocity and unchanged
coordinates after release. Coordinates include all fractional bytes.

At frame **3591**, after the diagonal player has stopped, external routine
`06:9E7C` writes movement `$3C` to P1. The persistent test ends immediately
before this explicitly identified interaction. That transition and the
remaining tail are not covered by B2; no movement meaning is inferred from
the number alone. The full instruction replay still checks the entire capture.

## Differential verification and reproduction

Generated tests cover 17 helpers at 12,000 inputs each, four terrain/landing
entries at 12,000 inputs each with synthetic RAM tile maps, and three complete
handler/animation entries at 12,000 bounded states each. The latter use valid
animation starts, dry/wet surfaces and no wind. Dispatcher verification covers
13 objects times all 256 movement bytes. Broader wind/integration evidence
remains in [CORE_VERIFICATION.md](CORE_VERIFICATION.md).

`MesenActionMotionReferenceTests` also checks isolated helper and complete
`$01/$20` handler transitions against both recorded returns and standalone
original-ROM calls. Interrupt-overlapped and truncated calls are counted and
excluded. Across A5 and the two B2 captures, **41,694 calls match**, with
600 interrupt-overlapped calls excluded and none truncated. Complete handler
counts are **1,525 idle** and **124 move**; other per-entry counts are in
the private JSON report. The two entire B2 captures replay **1,294,632 CPU
instructions** with zero mismatches and only PPU adoption.

Final validation: Release build zero warnings/errors; Core **67 passed**,
Content **23 passed**, oracle **78 passed / 1 skipped**, Python **49 passed**.
Core without private ROM: **29 passed / 38 skipped**. The ROM hash is unchanged.

```powershell
. ./scripts/Use-LocalDotnet.ps1
$env:KUNIO_ACTION_REPORT = "$PWD/research/traces/b2-action-references.json"
$env:KUNIO_CONTROLLED_REPORT = "$PWD/research/traces/b2-controlled-movement.json"
dotnet test tests/Game.Core.Tests -c Release --filter 'FullyQualifiedName~MesenActionMotionReferenceTests|FullyQualifiedName~MesenControlledMovementTests' --logger 'console;verbosity=detailed'
```

Capture preparation and invocation are documented in
[MESEN_SETUP_WINDOWS.md](MESEN_SETUP_WINDOWS.md). Reports, ROM, savestate and
traces remain ignored private artifacts. Solution-level test results are in
[EXECUTION_PLAN.md](../../docs/EXECUTION_PLAN.md).

## Boundaries and next work

B2 is complete for ordinary free movement `$01/$20` and the stated recorded
external context. This is not an autonomous all-object `ClassicMatch.Step`.
Movement `$21`, gameplay/audio animation commands, external interactions,
ball ownership, ordinary shots, AI and other handlers remain open. B3 starts
with kickoff `sub_B850`, then ownership and the ordinary shot. B4 must recover
all-object/mode scheduling, NMI and RNG timing before defining a server tick.
