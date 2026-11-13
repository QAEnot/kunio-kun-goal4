# Ball possession, contact, rolling and the ordinary shot — 2026-11-12

Completes stage B3: the carried ball, contact search and response (owner
acquisition/transfer), rolling after a pass, and the shot (movement 05),
whose ordinary case is super number 0 on the same code path as specials.

## Modules

| Module | Original routines |
| --- | --- |
| `ClassicBallCarry` | Ball movement 03 `06:8D6A`; far call `$0C` → `04:AF94` (attach to owner); `06:9FE0` (release) |
| `ClassicBallCollision` | `06:B1D3` free-ball contact search, `06:B217` carried-ball search, `B4E9/B508` strength, hitbox helpers `B301..B4E8` |
| `ClassicBallContact` | `06:AD41` contact response (8 categories) with `AF50`, `AF63..B02F`, `9EA5`, `9E8B`, `B044`, `B05D`, `B07B`, `A2D7` |
| `ClassicBallRoll` | Ball movements 01 `8FC8`, 06 `8F7B`, 07 `8FEE`; shared tail `900F..903A`; friction `94D9` |
| `ClassicShot` | Ball movement 05 `06:8EE9`; bank-04 `BA1B`, `BB1E`, `BBEC` (+`BC62/BC7F`), `BCE3`, `BDE3`, `BDC0`, `BB02`; bank-06 `96DA`, `A187` |
| `ClassicAnimationScript` | Complete `07:CEBD` interpreter (commands 00, FF, FE, FD, FC, F0, F1, F2); player animation now uses it |
| `ClassicCpuSpace` | CPU-space pointer reads for a given `$8000` bank; `07:C344` far-call RAM effects |
| `NesRandom.Next` | In-RAM `07:EE35` call including scratch `$0C` |

Also: `ClassicBallMotion.ResetPower` (`06:9856`); sound initialization
`07:C2E4` now covers all 80 table IDs `$01..$50`.

All tables (hitboxes, contact categories, offsets, super chains, shot scripts,
speed limits) are read from the user's ROM. No ROM bytes are embedded.

## Confirmed behavior (original-ROM execution)

**Contact search.** `B1D3` checks the ball hitbox against each object 0..11
(only the owner when `$5C & $0C`), using per-movement/subtype/frame hitbox
pointers. Overlap tests the Y, then X, then Z axis. The Y forward test
branches on carry while the X/Z forward tests and all reverse tests branch on
the sign flag, with the borrow chained into the second subtraction; this is
retained, not normalized to an interval test. X/Y differences use only the
low/high coordinate bytes. `B217` (carried ball) skips the owner's teammates
(same index parity), calls `9FE0` when the owner itself loses contact, and lets
an opponent act only if its `B508` strength class is strictly greater.

**Contact response `AD41`.** The category comes from `tbl_B097` by movement and
keeper-control flag. It writes the new owner `$04D6` and the ball movement/state
(`AD8B`), and may change the toucher's movement, copy wet-ball velocity, play
sounds, call the RNG (keeper save chance) and adjust the control nibble.
Retained quirks:

- `EC8F` leaves the jump target in `$0C/$0D`; the keeper RNG call then
  overwrites `$0C`.
- Early exits via `PLA/PLA` (`AF50`, `B02A`) return from `AD41` directly.
- For a keeper slot (`Y ≥ $0A`) with negative `$067C+Y`, `AFD2` reloads A from
  `$067C+Y` and compares that byte with the shot power as if it were HP.
- `AD41` returns its Y register, which `B217` compares with the owner: the
  toucher, the ball movement just stored (`TAY`), the table index or the
  `EC8F` jump index (2·category+2) depending on the exit path.

**Carried ball (03).** `04:AF94` copies the owner's velocity, position and
facing, then adds a per-animation offset (`tbl_B07C/B0D8/B0EF`); a left-facing
owner negates X through `EOR $FF` plus carry. The frame index is `ASL; ADC`
without `CLC`, so frame bit 7 enters as carry. A running owner (movement above
$20, not $2F) adds a 0..3 pixel lead from the frame counter and plays sound
$24 on lead 0. The far-call wrapper leaves `$F6` = target low byte
(`C366` reloads A instead of restoring it), `$F7` restored and `$4E` = 6.

**Rolling (01/06/07) and friction `94D9`.** Friction multiplies the velocity by
a table factor chosen by the ball surface (`$013C`, regardless of X) and the
wet flag, using 24-bit shifts and 16-bit sums. Components whose high byte is
0/$FF are nudged by $10 and clamped to zero. 07 applies an extra friction pass
when both high bytes are 0/$FF. 06 calls `977B` twice on a below-ground landing.

**Shot (05).** On entry `BA1B` copies the owner's facing/angle, finds a field
zone from X (mirrored for left), a difficulty column (+3 for a computer owner)
and height threshold, and may select a super from per-team/per-player tables;
shot power `$04F0` saturates at $FF. Then (once, via `$050F` bit 7) `BB1E` aims
at a goal point from Y bands and angle and calls `F691`; `BBEC` sets the subtype,
optional planar scaling (`9867` via far call $25), vertical speed, timer
(`BC7F` distance /8 when flagged) and gravity, and on its first call plays a
sound and integrates twice. Each step runs the shot script (`BDE3` → `CEBD`,
end handler `BCE3`), steering `96DA`, integration, power decay, speed clamp
`A187` (not for subtype 3) and `B1D3`; `BCE3` follows the super chain and a
zero entry ends the super and clears power. With no timer and no power left the
ball becomes movement 06.

**Sound.** The table `tbl_89FD` has 80 entries. Higher IDs read unrelated
bytes; `$51` points into RAM, `$70` into the stack page. Two corrections to the
previous port, both confirmed against the ROM: the priority loop tests the
index after two `INY` (not three), and the stream pointer `$00/$01` is re-read
on every `LDA ($00),Y` because indexed channel stores beyond `$07FF` wrap
through the RAM mirror and can overwrite it.

## Verification

Generated differential checks compare all non-stack RAM plus the surface array:

| Evidence | Cases |
| --- | --- |
| `94D9`, `AD41`, `B1D3`, `B217`, `8D6A`, `9FE0`, `8FEE`, `8FC8`, `8F7B` | 9 × 12,000 |
| `04:AF94` (bank 04 mapped) | 12,000 |
| `8EE9`, `96DA`, `A187`, `BA1B`, `BB1E`, `BBEC`, `BCE3`, `BDE3` | 8 × 12,000 |
| `C2E4` sound IDs `$01..$50` × 200 | 16,000 |

Total: **232,000** generated calls. All eight `AD41` categories are exercised
(e.g. 733/434/569/364/769/2,366/754/407, none 5,604); contacts changed the
owner in about 3,000 `AD41` and 645 `B1D3` cases. About half of the shot states
use super number 0. States are bounded synthetic match states on real movement
numbers (`< $5D`). A ROM call that reads unmodelled hardware must make Core
throw. A ROM call that indexes animation tables into stack bytes (return
addresses) is rejected by Core's stack-page guard. Both are counted: at most 19
per 12,000 for any entry.

Recorded isolated returns (A5+B2+B3 traces): **52,286** verified, 1,013
interrupt-overlapped excluded, none truncated. These include 170 `8D6A`,
146 `B217`, 236 `AD41`, 55 `B1D3`, 53 `8FEE`, 80 `94D9`, 34 `A187`, one `8EE9`.

Persistent retained state (`MesenPlayerBallActionTests`): Core now owns P1,
the ball request, the owner `$04D6`, every ball field and the shot globals
(`$04C9 $04F0 $050D $050F $0510 $0512 $0525 $051B..$051E`) from the first routed
step.

- **A (pass):** 5 carried steps with `B217`, request $04, launch, 2 rolling steps
  (65 calls).
- **B (shot):** 7 carried steps, request $05, 2 complete shot steps (71 calls).

Bank-03 code temporarily replaces ball X/owner and restores them (`03:A5E0..A610`).
The test accepts such writes only if every replaced byte returns to the
Core value before the next Core call.

## Limits

- Other objects, match mode, the call schedule and the sound driver come from the recording.
- The weather/object contact `B2A4` was ported on 2026-11-13 (`ClassicBallCollision.TouchWeather`);
  the ball against the goal frame and the goal itself (`B8C5`, `BA31`) is in `ClassicBallBounds`.
- Super-specific movements beyond what the shared code path exercises are verified only
  on generated states.
- Captures show one ordinary pass and one ordinary shot, not a goal, a keeper save or a tackle.

Full step scheduling, NMI/RNG timing and the match tick are stage B4.
