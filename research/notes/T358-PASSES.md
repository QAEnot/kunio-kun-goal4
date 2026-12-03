# T358 passes (E17.b, 2026-12-03; corrected and completed in E17.c)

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
  Sets `$0784` = 1 (use not traced).

| Case (in this order) | Profile ($2B) | Multiplier ($2C/$2D) |
|---|---|---|
| field state $57 = $22 or $62 | Y | original table 06:A4C6 ($100 ... $600) |
| `$072C` running (set pieces) | $10 if Y < 5 and the ball on the ground, else Y | original table (index $10: $A00) |
| no teammate (`$7BCD` = $FF) | Y (never flat) | original table |
| teammate, Z >= 7 (Z is even: sum >= 8, 128 px and more) | Y | **16:$9E45 by Z: $300 $300 $400 $400 $500 $500 $600 $600 $700 $700** |
| teammate, Z < 7, ball on the ground (`$7960` = the original's `$0386`, <= 0) and `$0492` bit 7 clear | **$10 (flat)** | **16:$9E85 by Z: $700 $900 $B00 $D00** |
| teammate, Z < 7, otherwise | Y | 16:$9E45 |

  So: a near teammate gets a ground pass, faster the farther he is; a far one a lofted pass faster than the original's (lower arc);
  without a teammate the original's lob to the fixed point.
- `$7BCD` is written only by the teammate search (0D:A385); a pass by a stored command (`$067E` bit 4) or the `$57` & $20 fallback
  keeps the last value.
- Then as the original: direction to the point (F691), velocity scaling, vertical speed 06:A4D8 (unchanged), flight timer 98D3.
- **No curl on passes**: holding Up or Down after a pass leaves both the lofted and the ground pass unchanged (runs).

### After the setup: lead and the held-pass shot (16:$8937, once a pass)
The ball's movement 4 handler calls, right after the setup (0C:8EB9 -> 3D:6B52), far $20 = 16:$8937 (`passes calls`: one hit a pass,
in the frame the ball leaves, with Z still the distance index), then goes the ground pass's way only if `$2B` = $10 and `$078F` = 0.
- **Lead (16:$8B05)**: unless `$072C` runs, with a teammate and Z < 7, the teammate's speed high bytes are added to the ball's: X
  clamped to -3..2 (`$03F6`), Y to -2..2 (`$0412`), high bytes only.
- `$078F` = 0. Then the **held-pass shot**, if: `$0759` = 1 (open play: `$5C` = 0 and the 5-frame timer `$072B` not running), the ball
  `$0465` = $84 (true for every pass here, the ground pass too: it becomes movement 7 only after this), its owner `$04D6` controlled by
  a pad (`$7800`), that pad's press counter `$7BB0` >= 3, and a direction held (`$07D0` & $0F).
- Press counter (12:$969D): low nibble +1 a call while A is held, at most $0F, not on the frame of a new press, 0 when A is up; the
  calls come every 4 frames (pace measured, phase not traced). The ball leaves 14-22 frames after the press in the hack, so >= 3 means
  "A still down at the kick": in the runs A held 18 frames or more turned the pass, 16 or fewer did not (the ball left at frame 18).
- Angles (04:B727): Up $00, Up-Right $20, Right $40, Down-Right $60, Down $80, Down-Left $A0, Left $C0, Up-Left $E0. The preset is
  chosen by the held direction from 16:$89D0 when the passer's `$04B0` < $80 (Up ... Down-Right; no Left, Up-Left, Down-Left: nothing
  happens) or 16:$89E0 (the others). The angle follows the held direction until the kick, so in play this only picks Up -5.5 / -5.0
  and Down 5.0 / 5.5.

| Held | vx | vy | vz (up) | `$0794` |
|---|---|---|---|---|
| Right / Left | ±6.0 | 0 | 6.5 | $1E / $2E |
| Up | 0 | −5.5 (89D0), −5.0 (89E0) | 6.5 | $9E |
| Down | 0 | +5.0 (89D0), +5.5 (89E0) | 6.5 | $DE |
| Up-Right / Up-Left | ±4.53 | −4.04 | 6.5 | $0F / $1F |
| Down-Right / Down-Left | ±4.53 | +4.04 | 6.5 | $2D / $3D |

  (px per frame; bytes: X $0402/$03F4, Y $041E/$0410, Z $043A/$042C, then `$0794`; table 16:$8A00, written through 16:$89F0's
  pointers.)
- The ball becomes the shot movement $05 (`$0465` = $85, `$0448` = $80) and `$078F` = $10.
- **Curl (16:$8400)**: the shot handler's 06:96DA, after its own gates (no super subtype, a human owner, a held direction), jumps to
  3D:6B2F, which for the ball with `$04C9` = 0 and `$078F` running calls 16:$8400 instead of the original's curl:
  - sideways and diagonal shots (`$0794` bit 7 clear): Down adds to the Y speed, Up takes from it, $50 a frame ($30 for the diagonals,
    which also change the X speed by $30: Up-Left and Down-Right shots get +X with Up, -X with Down; Up-Right and Down-Left the reverse);
    a speed whose high byte is 5 or more (adding) or below -4 (taking) stays;
  - upward and downward shots (bit 7 set): Right adds $50 to the X speed, Left takes it.
- **Flight (3D:$7000 in the shot handler 0C:8F2D)**: where the original checks the shot timer `$04C9` before letting the shot fall
  into movement $06, the hack also keeps the shot while `$078F` runs: with `$5C` = 0, `$0465` = $85 and the ball above the ground
  (`$796C` = `$0392`, 1-$7F) it counts `$078F` down (twice on a wet ball, `$050D` bit 7) and skips the fall; otherwise `$078F` = 0.
  So the shot flies (and curls) for 16 handler frames.
- The ball's power reset (06:9856, hooked at 3D:6439) also clears `$078F`, `$0784`, `$078B`.
- Runs: with A held 60 frames and each of the 8 directions held from frame 16, the pass turned at frame 19 and the ball went that way
  (e.g. Up: Y $C2 -> $B2 -> $9C at frames 14, 29, 44; Right: X $27D -> $28F -> $2A7). A ground pass held the same way turns too
  (`passes calls 90 40`: X $29B -> $2B7, height 0 -> 31 in 20 frames, `$0465` = $85).

### Other changes on the way (not passes)
- 0D:BEF0 replaces the passer's human check: for 4 frames after field states $44/$48 (`$7BBE` of the owner's side, 12:$85C8) the
  passer counts as the computer; it also clears bit 7 of `$065A`/`$065B` when a pad controls the keeper (the hack's Select).
- 0D:A302: while `$072C` runs a human's direction is not stored (the stored command `$067E` is used).
- 0D:A33D: a pass meant for the captain goes to the object the pad controls (`$7BFC`): the hack's control.

## Summary for the remake
| Press | T358 |
|---|---|
| A, released before the ball leaves | the pass: to the nearest teammate in the held direction (45°); near: on the ground; far: lofted (faster than the original); no teammate: the original's lob to a fixed point; to a near teammate the ball leads him. Same for any press length. |
| A held until the ball leaves + a direction | any pass (ground or lofted) becomes a high shot in the held direction (presets above), curled by Up/Down (sideways) or Right/Left (upward/downward) for 16 frames |
| set pieces | the direction is ignored; the original's profile; no lead; no shot outside open play |

## Hypotheses / open
- `$0784` (set to 1 by every pass profile, cleared with the power reset): use not traced.
- The press counter's phase (which frame of 4) and the exact frames of `$072B`/`$072C`/`$7BBE` relative to the objects: not traced.
- The A+B hook's purpose (no jump for field players?) was read, not run.
- Field states $57 = $22/$62 are taken as set pieces from their use with `$072C`; not run.
- How a human of the second side (pad 1) is handled was not run (the code indexes by side).
