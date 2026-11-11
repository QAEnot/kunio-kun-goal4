# First Game.Core modules — 2026-11-11

Follow-up: [MOTION_REFERENCES.md](MOTION_REFERENCES.md) adds 35 complete recorded
calls with autonomous verification; [CONTROL_MODEL.md](CONTROL_MODEL.md)
corrects previous assumptions about the control flag and packed-field bits.

## Scope and implementation

ROM identity is checked by `LocalAssets` against SHA-256
`39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.
No ROM or supplied disassembly was changed. No ROM tables/assets are embedded
in the new production modules.

| Module | ROM evidence | Verification |
| --- | --- | --- |
| FixedPointMath | 06:9BAD..9BCD, file 0x19BBD | Carry/sign/wrap boundary cases plus X/Y/Z comparisons inside integrator tests |
| NesRandom | 07:EE35..EE59, file 0x1EE45 | All 65,536 packed states against original routine, including zero; output A, preserved X/Y/SP checked |
| InputEdges | 07:EDF5..EE05, file 0x1EE05 | All 65,536 previous/current byte pairs, each run through the original four-pad loop |
| ClassicMotionIntegrator | 06:9B95..9CC8, file 0x19BA5 | 19,014 original-ROM calls, all non-stack RAM bytes compared |

Integrator cases: 8,960 combinations of screen/index/timer/state/wet flag/
subtype/wind gate, 54 explicit position/velocity boundaries, and 10,000
seeded random RAM inputs (`System.Random(0x9B95)`, test-only).
All calls require `UnknownRead == false`. R6=12/R7=13, PRG mode 0 are
explicit. The Core implementation has no Unity dependency or floating point.

The motion module deliberately accepts a 2048-byte Classic RAM span. This is
the literal-translation stage, not the final Extended object model. Its public
contract is RAM state only, not final CPU flags/registers or bus timing.
The oracle's artificial JSR/RTS stack region is excluded from comparison.
Scratch bytes $0513..$0516 and every other non-stack byte are included.

Confirmed in these ROM calls: old velocity updates Z before gravity; expiring
action timers still skip gravity that call; the ball-only decrement saturates;
screen gates skip Y only; index 13 returns before Z/gravity/wind.
Wind words use low/high addresses $0600/$05FF and $0602/$0601. Ball state
bit $20 prevents wind; otherwise $050D bit 7 doubles the shared wind words
in place before adding them. Player eligibility uses state bit $80.
Mutation of shared wind means call ordering matters; it is not a constant
external force that can be independently applied to every object.

## Pad input to action number (stage A4)

| Module | ROM evidence | Verification |
| --- | --- | --- |
| ClassicPadGestures.Update | 07:FAEE..FBA8, file 0x1FAFE | 100,000 calls (4 pads x 25,000 biased random RAM images) |
| ClassicPadRouter.Route | 04:B4C9..B726, file 0x134D9 | 100,000 calls (4 pads x 25,000 biased random RAM images); mapper R6=8/R7=9 (source bank 04) |

Confirmed by ROM execution:

- `04:B4C9` is a complete subroutine (no indirect jump). Gate: `$0568+pad`
  non-negative, bit 7 of `$0650+object` clear, `$0479+object` negative.
  It then runs `07:FAEE` for the pad, copies hold/press/gesture bytes into
  `$1D..$21` and selects a context 0..5 and a state class 0..3.
- `04:B737` holds 7 words (context 6 unused); each points to 4 words, one per
  state class, which point to 12-byte **rule tables**. Rules are tried in a
  fixed order of button and state conditions; the first non-negative byte is
  stored as the action number `$0479+object`. Otherwise fixed actions $01, $1D,
  $20, $21, $24, $25, $27 or $2A may be stored and the angle `$04B0+object` is
  set from 04:B727 by the direction bits.
- `07:FAEE` maintains a two-frame window for pressing both A/B buttons
  (07:FBA9) and a six-frame window for repeated direction presses (07:FBAA).
- Fuzzing reached all six contexts, field/keeper/other objects and 50+ action
  numbers. Distribution is printed by the test; it is not a gameplay frequency.
- The original can loop forever at 04:B5EB if a rule byte 0 is negative with
  state bit 7 clear. Only class-1 tables have a negative byte 0 and class 1
  implies bit 7 set, so the loop is unreachable; a local-ROM test checks this.
  Core keeps an explicit `ClassicRomHangException` for that branch.

Not covered: the kickoff branch `sub_B850` (04:B4B2 when `$5C` bit 0 is set),
the action handlers that consume `$0479`, and the meaning of action numbers.

## Vertical motion setup (stage A2)

| Module | ROM evidence | Verification |
| --- | --- | --- |
| ClassicVerticalMotion.Stop | 06:9B34..9B48, file 0x19B44 | 1,216 calls: 19 objects x 64 seeded RAM images; A=0, X/Y preserved |
| ClassicVerticalMotion.Launch | 06:9B60..9B7A, file 0x19B70 | 4,864 calls: 19 objects x all 256 profile bytes; A, Y and carry also match |
| ClassicVerticalMotion.LaunchWithSharedProfile | 06:9B5D, file 0x19B6D | 4,864 calls: 19 objects x all 256 values of $0493 |

Confirmed (ROM execution): `sub_9B34` clears gravity, Z velocity and Y velocity
but leaves X velocity; `sub_9B60` loads Z velocity from word `profile` of
`tbl_9B7B` (index `(profile*2) mod 256`) and gravity from the single word at
06:9B93 for every profile; out-of-table profiles read the following PRG bytes.
Registers on return (A = gravity high byte, Y = profile*2, C = profile bit 7)
are verified but are not part of the Core contract; callers must be checked.

Profile domain (static, all call sites in bank 06): 25 direct `JSR sub_9B60`
calls load immediates 0, 1, 2, 3, 4, 5, 6, 8, 9, 10; 06:882A loads 7 or 11 from
`tbl_8833`. Together all 12 table words are referenced. Entry 06:9B5D is
dispatch entry $28 of the fixed-bank table at 07:C3C0 (score screen) and reads
$0493, written only at 02:B293/B29A/B2A1 with values 0, 2, 3, 4, 7, 10.
The gameplay meaning of individual profiles is not established.

## ROM table source (stage A1)

Decision 2026-11-11: mechanic tables are read at run time from the player's
own ROM; no ROM bytes are embedded in source, tests or builds.
`ClassicRomImage` (Game.Content) checks the iNES header (mapper 4, 128 KiB
PRG, 128 KiB CHR, no trainer, exact file size) before SHA-256, so errors say
what is wrong, then exposes PRG as `ClassicPrgRom` (Game.Core).
`ClassicRomAddress.Source(bank, cpu)` follows listing notation: source banks
00..06 at $8000-$BFFF map to physical banks 2n/2n+1; fixed bank 07/FF at
$C000-$FFFF maps to 14/15. Reads never cross an 8 KiB window implicitly.
Local-ROM tests compare reads with the oracle's MMC3 CPU reads for all
16 banks and for tbl_9B7B (06:9B7B) and tbl_B737 (04:B737).

## Test results

Release build: zero warnings/errors, .NET SDK 8.0.428 on Windows x64.
Core tests: 15 passed (three ROM differential tests, twelve synthetic cases).
Oracle tests: 32 passed, one empty-capture test skipped.
Python research suite: 36 passed on final rerun. The listing audit still has
zero mismatches and the ROM hash is unchanged. With no ROM available, Core
tests give 12 passed and 3 explicitly skipped. Network test project still
contains no tests.

## Limits and next evidence

The oracle runs CPU instructions without cycle-accurate PPU/APU emulation.
Exhaustive or seeded agreement is evidence for these isolated transitions,
not proof of every CPU opcode or complete match parity. Hardware controller
sampling/retry is outside InputEdges; only the post-sampling loop was tested.
RNG call scheduling, match tick rate, reset seeding, movement caller order,
landing/collisions and gameplay interpretation of flags still need evidence.
No new GUI session or matched idle/direction/ball experiment was performed.

Next: document control-field accesses and extract runtime call evidence from
available traces; obtain known-state player/ball before/after captures for
uncovered cases. `sub_9B34` and table-driven `sub_9B60` remain unported.
