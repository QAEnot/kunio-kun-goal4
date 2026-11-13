# Action transition and planar motion — 2026-11-12

## Scope

Stage B1 recovers and ports the transition from pending action `$0479+X`
to movement `$0459+X`, movement-table selection and state reconstruction.
The first B2 components port horizontal velocity, friction and facing helpers.
This note records the B1 evidence set and initial B2 helpers. B2 has since
completed the normal idle/move handlers and persistent controlled-player
replay; see [GROUND_MOVEMENT.md](GROUND_MOVEMENT.md). An autonomous
`ClassicMatch.Step` remains open.

All tables come from the user's verified ROM through `ClassicPrgRom`.
No original table bytes or assets are embedded. Bank notation below is the
16 KiB source-bank notation; source bank 06 uses physical MMC3 banks 12/13.

## Confirmed static call order

The ordinary path at `06:BD6A` (file `0x1BD7A`, `$57 & $20 == 0`) calls
`06:BE32` for objects 0..11 in ascending order. Each call runs:

1. `AA19`: consider the pending action and movement priority.
2. `07:C276`: fixed-bank trampoline, table index 2 to `03:8003 -> B999`.
   This is an additional movement-initialization/team-command path, not the
   `03:8339` AI action selector. It has not been ported in B1.
3. `802D`: select the movement handler using `$0459` and table `803F`.
4. `B2A4` (contact with the weather object 13, `ClassicBallCollision.TouchWeather`), then
   fixed-bank `EB8C` (sprite priority list, `ClassicSpriteOrder`); both ported 2026-11-13.

After **all** 12 object handlers, the separate loop at `BD7D..BD85` calls
`AAC8` for all 12 players. Ball handling follows. State reconstruction must
not be silently moved inside a new per-player update loop.
Other screens/modes have different callers; their scheduling remains separate.

The pending action is a request, not an unconditional handler jump. At
`AA19` the state bits and ROM table flags can reject it; a nonzero current
priority requires a **strictly higher** requested priority. When the movement
has bit 7 clear, initialization is pending and the action byte is retained.
When the request is consumed or rejected normally, `$0479` becomes `$FF`.
Selecting the same movement preserves its initialization bit.

`9927` marks the movement initialized (bit 7) and clears animation timer,
frame and subtype at `$0087+X`, `$0094+X`, `$046C+X`.
`802D` uses byte-wrapped `movement * 2`, so initialized movement aliases the
same table entry. It writes the handler pointer to `$2C/$2D`; the Core resolver
returns that pointer without executing it. Table indices outside the normal
movement domain retain the original byte wrapping, not invented semantics.

## Ported interfaces and evidence

| Core operation | Original entry | Verification |
| --- | --- | --- |
| `ClassicActionTransition.ApplyPending` | `AA19` (player), `AA14` (ball rules) | 12,000 biased original-ROM cases per entry |
| `UpdateState` | `AAC8` (player), `AAC3` (ball rules) | 12,000 cases per entry |
| `InitializeMovement` | `9927` | 12,000 cases |
| `ResolveHandler` | `802D..803C` | 3,328 original indirect jumps: 13 object indices × all 256 movement bytes |
| `ClassicPlanarMotion.SetVelocity` | `994C` | 12,000 cases |
| `SetProfileVelocity` | `99EB` | 12,000 cases |
| `ApplyFriction` | `9A7A` | 12,000 cases |
| `UpdateFacing`, `UpdateAnimationFacing`, `UpdateAngle` | `9CE4`, `9CF8`, `9D19` | 12,000 cases each |

All **132,000 subroutine calls** require no unknown reads and compare all
non-stack RAM bytes, including scratch. Public object domain is 0..12
(players/keepers/ball). This is not a claim about arbitrary weather objects.
CPU register/flag equivalence is not part of these Core contracts.

Four synthetic tests run without a ROM: request retention before initialization,
priority rejection/acceptance, shift-by-shift vector rounding, and friction
crossing zero while preserving vertical velocity.

## Arithmetic findings

- `994C` contains **LDA immediate followed by BEQ**, not CMP, in the non-$21
  path. Both nonzero loads fail their zero branches; all non-$21 movements
  reaching this entry select speed row 7. The port preserves this confirmed
  behavior instead of replacing it with apparent intent.
- Movement `$21` selects speed rows from surface, speed-type bits and state.
  The scalar lookup and wet-ball subtraction use byte arithmetic and wrapping.
- `99F3` calculates X/Y velocity by testing scalar bits, adding the current
  vector and arithmetic-shifting each vector component after every iteration.
  Negative rounding and final scratch words depend on operation order; a
  single multiply/divide would not preserve all cases. Even scalar zero runs
  one iteration and shifts the scratch vector once.
- `9A7A` chooses a ROM word using byte-wrapped profile/surface indexing and
  adjusts each signed velocity toward zero. A sign change clamps the result
  to zero. Out-of-domain table reads still follow original byte/word wrapping;
  the port does not reinterpret arbitrary table words as positive friction.
- Facing updates leave direction unchanged for `$FF` or zero-angle requests;
  the angle updater falls back to `direction | $40` only for `$FF`.
- No ported helper calls the RNG. This does not establish RNG scheduling in
  the unported handlers or the complete match loop.

## Recorded-match verification

`MesenActionMotionReferenceTests` reconstructs full RAM from A5 snapshots and
ordered writes. At each mapped helper entry it independently runs Core and
the original ROM to RTS, then compares both with the recorded real return.
It verifies **11,402 calls**; **114 interrupt-overlapped calls** are explicitly
excluded and no call is truncated. Nested facing-helper calls are counted
independently. The excluded calls are not claimed as isolated references.

| Entry | Verified recorded calls |
| --- | ---: |
| `AA19` | 2,476 |
| `AAC8` | 2,475 |
| `9927` | 335 |
| `994C` | 778 |
| `9A7A` | 1,657 |
| `9CE4` | 1,997 |
| `9CF8` | 1,561 |
| `9D19` | 123 |

`AA14`, `AAC3` and `99EB` were not observed in these A5 windows; they have
generated ROM verification only. The private report
`research/traces/b-action-motion-references.json` records per-entry counts and
field-player action/movement timelines, and can be regenerated with:

```powershell
. ./scripts/Use-LocalDotnet.ps1
$env:KUNIO_ACTION_REPORT = "$PWD/research/traces/b-action-motion-references.json"
dotnet test tests/Game.Core.Tests -c Release --filter FullyQualifiedName~MesenActionMotionReferenceTests --logger 'console;verbosity=detailed'
```

Important A5 context: the initial field movement is `$8A`. The first direction
requests are sampled and routed, but `AA19` rejects them while that movement's
priority blocks replacement. In the held-Right recording, the transition to
movement `$20` occurs at frame 3503. In the short double-tap recording, both
Right taps precede that transition, so the recording proves input/gesture
sampling, **not two successful movement starts**. A new move/release experiment
should start after the initial movement finishes.

## Remaining implementation at the B1 checkpoint (historical)

The first end-to-end B2 acceptance criterion is still open. `01` at `80FA`
and `20` at `83F3` call animation, surface, pre-integration, landing, collision,
possession and follow-up helpers beyond the ported primitives. The existing
`ClassicMotionIntegrator` supplies the integration operation, but connecting
only these recovered pieces would skip observable RAM changes and produce
an unverified partial match step.

Next: port the remaining dependencies of these two handlers; obtain a later
common state for controlled move/release; compare complete handler transitions
and coordinates after each logical step. Kickoff `sub_B850`, ball ownership,
ordinary shots and whole-match NMI/RNG timing remain B3/B4 tasks.

The later B2 work closes the handler and coordinate checks above within its
documented single-player scope; see [GROUND_MOVEMENT.md](GROUND_MOVEMENT.md).

## Validation at the B1 checkpoint

2026-11-12: Release build with zero warnings/errors. Core **53 passed**,
Content **23 passed**, oracle **76 passed / 1 skipped** (existing empty trace),
Python **49 passed**. Core without ROM: **29 passed / 24 skipped**.
No ROM was changed. No complete B2 coordinate/input replay is claimed.
