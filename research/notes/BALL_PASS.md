# Ball movement 04: target selection and launch — 2026-11-12

## Scope and implementation

Third B3 increment ports the complete movement-04 handler `06:8E8F`,
its pass setup `A2FA`, fixed-bank direction/target arithmetic, and landing
dependencies. The normal ball dispatcher pointer selection `06:8C9D` is also
ported; it does not execute unimplemented handlers automatically.

| Module | Original routines |
| --- | --- |
| `ClassicBallPass` | `8E8F`, dispatcher selection `8C9D`, surface `977B`, wet timer `97B1`, wet-height clamp `983F` |
| `ClassicPassSetup` | Complete `A2FA..A41A` target choice and launch setup |
| `ClassicTargetGeometry` | `07:F67D/F691` direction/vector, `F96A` angular-window target search and their internal dependencies |
| `ClassicUnsignedMath` | `07:F4C1` divide 24 by 16 bits, `F5E4` multiply 24 by 16 bits, including RAM scratch/overflow behavior |
| `ClassicBallMotion` | `9CC9`, `9475`, `949C`, `9867`, `A47D`, `A4D8`, `98D3`, `9642` |

All lookup tables remain in the user's ROM. New code uses integer arithmetic
and original RAM fields without Unity, trigonometric functions or extracted
table/assets embedded in source.

## Confirmed behavior

`A2FA` uses owner control, team command and mode to choose between an explicit
target, a same-parity search and directional fallback coordinates. The search
excludes the existing owner and uses the original angular window and distance
estimate. It replaces the selected candidate on equal estimated distance.
An explicitly chosen target receives `$0668+target = $22`; a separate
context-dependent branch can adjust its target X coordinate.

`F691` computes signed wrapped coordinate differences, absolute components,
and a quantized direction/vector using fixed ROM tables and integer division.
It preserves the original `$2A/$2B` caller scratch while exposing other scratch
changes. On an equal-component diagonal with delta X nonnegative and delta Y
negative, `07:F741` reads RAM `$69`
instead of immediate `$69`; that dependency is retained literally.

The pass profile `A47D` adds only the low bytes of two shifted distances;
the addition wraps before clamping. `9867` multiplies the chosen factor and
signed vector with 24-bit intermediates, including fractional residues.
`A4D8` derives vertical velocity from the larger planar component, clamps it,
then subtracts the original height adjustment. Flat-pass profile `$10`
clears Z velocity and bypasses this calculation. `98D3` predicts a wrapped
timer using the original iterative arithmetic, not a continuous physics formula.

The divider retains the original leading-bit exit: dividend 1 / divisor 1
returns zero in this routine. A zero divisor clears quotient/remainder fields
while leaving unrelated scratch intact. These corner cases are verified
against ROM, not corrected to conventional arithmetic.

`8E8F` initializes movement, copies owner facing/angle, clears negative
integer height and calls `9CC9/A2FA`. It then animates and integrates in the
original order. A flat launch clears Z velocity and selects movement `$07`.
The other branch decays power, may select `$06` on negative vertical velocity,
and applies the original dry/wet landing tail. Fractional height is not
silently cleared by integer-height clamps.

`9475` has another preserved detail: on its eligible counter tick, remaining
positive power below ten is raised to ten; zero stays zero. Surface and wet
timer rules are separate from the player's landing procedure.

## Verification

Generated differential checks compare all non-stack RAM and the surface
array inside the stack page:

| Evidence | Cases |
| --- | --- |
| Thirteen arithmetic/launch/animation/geometry entries | 156,000 |
| Complete `A2FA` setup | 12,000 |
| Complete `8E8F` and three surface/landing helpers | 48,000 |
| Ball dispatcher pointer selection | 3,328 (13 objects × all 256 movement bytes) |

Total new full-ROM helper/handler calls: **216,000**, plus the dispatcher
checks. Launch and complete-handler inputs use bounded match coordinates,
valid owner slots, synthetic dry/wet terrain, no wind and bounded heights.
Flight-timer generation uses physical velocity/gravity inputs; arbitrary
nonterminating loops are not declared valid match states. Guards make
nonterminating lookup/search/prediction inputs fail explicitly.

The expanded isolated recorded comparison verifies **51,460 returns**;
834 interrupt-overlapped calls are excluded and none are truncated. This
includes 408 `F691`, 412 `F4C1`, 100 `F67D`, and the surface/animation helpers.
`A2FA`, `8E8F` and `F96A` each have one interrupted call and zero accepted
isolated returns in this capture set.

Three no-ROM tests cover signed fractional multiplication, wrapped profile
selection and divider corner/scratch behavior using invented fixtures.

Existing A5/B2/B3 recordings are reused by `MesenActionMotionReferenceTests`.
The larger calls can cross NMI/IRQ; these are excluded from isolated full-RAM
comparison, with per-entry interruption counts in the private JSON report.
In particular, the launch/setup/search calls in the short B3 A capture have
no accepted uninterrupted isolated return. Their generated-ROM verification
and the retained-state check below are distinct evidence sets.

## Retained player/request state through the first ball launch

The B3 A regression now keeps the existing Core-produced request through
full `AB0B` acceptance, then owns the ball's coordinate, velocity, animation
and launch fields through the complete `8E8F` call. Ball state before request
acceptance is recorded context; this is an explicit initial-state boundary,
not a claim that the preceding attached-ball handler is ported.

The launch enters at frame 3420 and returns at frame 3421, crossing NMI.
At the return the test compares the retained fields with Mesen, requires
nonzero planar velocity and actual coordinate displacement, and checks that
Core selects movement `$07`. No retained ball fields are adopted during
launch. The A path now verifies **36 calls**, including one complete ball
launch; B still verifies **47 calls** and stops before unported movement `$05`.
External objects, match/sound-driver context and scheduling remain recorded.

The check ends before `$07` runs. It does not yet verify a multi-step ball
trajectory, collision response or an actual owner transfer. NMI overlap in
this launch does not count as isolated full-RAM parity: only the explicitly
retained player/ball fields are compared at its real return.

```powershell
. ./scripts/Use-LocalDotnet.ps1
$env:KUNIO_ACTION_REPORT = "$PWD/research/traces/b3-pass-references.json"
$env:KUNIO_PLAYER_ACTION_REPORT = "$PWD/research/traces/b3-persistent-pass"
dotnet test tests/Game.Core.Tests -c Release --filter 'FullyQualifiedName~ClassicBallMotionTests|FullyQualifiedName~ClassicPassSetupTests|FullyQualifiedName~MesenPlayerBallActionTests|FullyQualifiedName~MesenActionMotionReferenceTests' --logger 'console;verbosity=detailed'
```

No new emulator capture is required for these checks. ROM, traces, snapshots
and generated reports remain ignored private artifacts.

Final validation: Release build zero warnings/errors; Core **109 passed**,
Content **23 passed**, oracle **82 passed / 1 skipped**, Python **49 passed**.
Core without private ROM: **36 passed / 73 skipped**. ROM hash unchanged.

## Remaining B3 work

Movement `$07` calls ball friction and collision search/response (`B1D3`
and dependencies); port it before claiming continuation of the flat pass.
Movement `$05` routes through fixed-bank trampolines into other-bank shot/super
logic; its ordinary branch needs separate recovery and verification. Continue
with persistent ball trajectories, ordinary shots and actual acquisition or
transfer of ownership. Full scheduling, NMI/RNG timing and screen logic remain B4.
