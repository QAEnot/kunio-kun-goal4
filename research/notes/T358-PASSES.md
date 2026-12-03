# T358 passes (E17.b, 2026-12-03)

Asked by the developer: how every pass of the T358 hack works (the kickoff pass excluded), after E17.a's own hold rule turned out
wrong in play. Found with `research/T358Sprites passes <mode>` (runs of `T358Machine`: possession by pad 0's player, presses,
directions, holds) and `research/tools/t358_dis.py`. Addresses: 8 KiB bank and CPU address (16:$9D92 = bank $16 at $8000). Where the
hack keeps the original's code, the original's address is named (06:A2FA).

## Confirmed

### Control and input (RAM moved by the hack)
- Held buttons `$07D0+pad`, new presses `$07E0+pad` (A = $80, B = $40, Select = $20, Up $08, Down $04, Left $02, Right $01); the
  combined A/B state and its pair counter (the original's `$056C`/`$0578`) at `$7830`/`$7840`; positions at `$78A0/$78C0` (X),
  `$7900/$7920` (Y); screen Y `$79E0`, lifted Y `$79C0` (height = their difference).
- A pad controls one object, `$7800+pad` (pad 0: object 0, the captain). With `$0757+pad` = 1, Select toggles it with the side's
  goalkeeper (12:$85FB: `EOR #$0A`). There is no switching to the player nearest the ball.
- **Press counter** `$7BB0+pad`: +1 every 4 frames while A is held, at most $0F (60 frames), 0 on the release (written at 12:$96C8).
  `$7840` keeps counting past it.

### The pass press
- Pass = A, as in the original: the pad router's rule table (09:$B737, the original's 04:B737, one byte changed: $B788 $31 -> $07,
  context 0) gives action $0A on the rising edge after the A/B pair window. Kicked the same way for any press length: in the runs the
  player is in movement $0A 3-7 frames after the press and the ball leaves 14-22 frames after it (hold 3, 30, 70, 130, 200 frames:
  the same pass).
- A hook at the start of the A branch (09:$B617 -> 08:$8680) drops A+B for a field player (no action that frame).

### Target and direction (0D:$A2FA, the original's 06:A2FA with changes)
- Direction: the passer's `$04B0` (the direction held when the ball's movement 4 starts, about 14 frames after the press); none
  held: the facing, forward. Ignored (as for the computer) when the passer is not a human (0D:$BEF0: `$0650` bit 7, or for 4 frames
  after field states $44/$48 by `$7BBE`), or while `$072C` runs (5 frames after a field state with `$5C & $0C`: the set pieces).
- Target: the nearest teammate in a 45° window around the direction (07:F96A, unchanged); stored in `$7BCD` ($FF: none) and given
  order $22. A pass meant for the captain (objects 0/1) goes to the object the side's pad controls now (`$7800`), once per request
  `$7BFC` (set by 06:$AD16 when the team has no order).
- None: the original's point at a fixed offset in that direction (06:A41B table, unchanged).

### Height and speed (16:$9D92, replaces the original's 06:A47D; called as far $68)
- Distance index as the original (`|dx| / 16 + |dy| / 16`), but finer: Z = min(sum, $12) & $1E; the original's Y = min(Z, $0E) & $0E.

| Case | Profile ($2B) | Multiplier ($2C/$2D) |
|---|---|---|
| field state $57 = $22 or $62, or `$072C` running (set pieces) | Y | original table 06:A4C6 ($100 ... $600) |
| no teammate (`$7BCD` = $FF) | Y | original table |
| teammate, Z >= 7 (112 px and more) | Y | **16:$9E45 by Z: $300 $300 $400 $400 $500 $500 $600 $600 $700 $700** |
| teammate, Z < 7, ball on the ground (`$7960` <= 0) and `$0492` bit 7 clear | **$10 (flat)** | **16:$9E85 by Z: $700 $900 $B00 $D00** |
| teammate, Z < 7, otherwise | Y | 16:$9E45 |

  So: a near teammate gets a ground pass, faster the farther he is; a far one a lofted pass faster than the original's (lower arc);
  without a teammate the original's lob to the fixed point.
- Then as the original: direction to the point (F691), velocity scaling, vertical speed 06:A4D8 (unchanged), flight timer 98D3; far
  $20 after the setup (0C:$6B52). A flat pass becomes movement 7 at once, unless `$078F` is set (see below).
- **No curl on passes**: holding Up or Down after a pass leaves both the lofted and the ground pass unchanged (runs).

### The held-pass shot (16:$8937, every frame)
Conditions: `$0759` = 1 (open play: `$5C` = 0 and the 5-frame timer `$072B` not running), the ball in the first frames of a lofted pass
(`$0465` = $84), its owner `$04D6` controlled by a pad (`$7800`), that pad's press counter `$7BB0` >= 3 (A held about 12+ frames, still
down: in the runs A held 18 frames or more turned the pass, 16 or fewer did not; the ball left at frame 18), and a direction held
(`$07D0` & $0F). Then:
- The ball's speeds are replaced by a preset for the held direction (16:$8A00, chosen by 16:$89D0 when the pass heads right, `$04B0`
  < $80, or 16:$89E0 when it heads left; the table heading right has no Left, Up-Left, Down-Left: nothing happens):

| Held | vx | vy | vz (up) |
|---|---|---|---|
| Right / Left | ±6.0 | 0 | 6.5 |
| Up | 0 | −5.5 (heading right), −5.0 (left) | 6.5 |
| Down | 0 | +5.0 (heading right), +5.5 (left) | 6.5 |
| diagonals | ±4.53 | ±4.04 | 6.5 |

  (px per frame; bytes: X $0402/$03F4, Y $041E/$0410, Z $043A/$042C; a seventh byte to `$0794`.)
- The ball becomes the shot movement $05 (`$0465` = $85, `$0448` = $80) and `$078F` = $10. The shot handler (0C:$8F00, the original's
  shot flight) runs, with **06:96DA's curl**: the owner's held direction bends it while no super is on. `$078F` counts down (0C:$7006:
  1 per handler run, 2 on a wet ball) while the ball flies as $85 and is above the ground, and keeps the shot from ending into the
  falling movement $06 until it is 0.
- Runs: with A held 60 frames and each of the 8 directions held from frame 16, the pass turned at frame 19 and the ball went that way
  (e.g. Up: Y $C2 -> $B2 -> $9C at frames 14, 29, 44; Right: X $27D -> $28F -> $2A7).
- A ground pass never turns (it is movement $07 from its first frame, so `$0465` = $84 is not seen).

## Summary for the remake
| Press | T358 |
|---|---|
| A, released before the ball leaves | the pass: to the nearest teammate in the held direction (45°); near (< 112 px): on the ground; far: lofted (faster than the original); no teammate: the original's lob to a fixed point. Same for any press length. |
| A held until the ball leaves (≈ 18 frames) + a direction, lofted pass | the ball flies as a shot in the held direction (presets above), curled by the held direction; not backwards to the left when the pass heads right |
| set pieces | the direction is ignored; the original's profile |

## Hypotheses / open
- `$0794`'s seventh byte (values $0F ... $DE by direction): not traced (spin or the shot's animation).
- The A+B hook's purpose (no jump for field players?) was read, not run.
- Field states $57 = $22/$62 are taken as set pieces from their use with `$072C`; not run.
- How a human of the second side (pad 1) is handled was not run (the code indexes by side).
