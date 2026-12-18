# Character skills: registry (original and T358, 2026-12-18, static reading)

Skills are the bits of roster byte 3 (`$04F1+X`, loaded by far $1F: original 01:BC12, T358 bank $16 `$9500` via far
call $38, pointers big-endian at $16:`$95C0`). **T358's 84 roster records equal the original's byte for byte**, skills
included (script: roster table $16:`$95C0` against 01:BD18 through the id map of T358-LINEUP.md).

A skill is a substitution: when the player starts base movement B, 06:A03F tests bit Y of `$04F1+X` (Y = 0 is mask
$80) and replaces B with the skill movement S (`ClassicAirMovement.Skill`). So a skill has no button of its own: it is
the base move done by a player who has the bit. The AI reads some bits to choose actions (03:8529, 03:8DAC).

## Buttons of the base moves (pad router 04:B4C9, rule tables 04:B737; confirmed by the tables)
`$0570` edges: $80 = A+B (jump), $40 = A, $20 = B; `$057C` = double tap of a direction. Contexts: 0 loose ball,
1 the other team has it, 2 own team has it and the player holds it, 5 keeper. Class 0 ground, 1 air.
- $30: A+B on the ground (any field context); keeper's A+B is $52.
- $19: B while the movement is $02 (running), other team has the ball. $22: B otherwise (same context); $23: A.
- $3B / $42: B / A in the air, other team has the ball.
- $31: B with a direction on a loose ball (and B while running there). $32 / $33 / $34: B in the air on a loose ball
  (towards the facing / no direction / up-down).
- $24: double tap up or down while running (fixed action B6BC, state $08 with $50).
- $41: keeper's B (context 5).

## Registry

| Mask | Y | Base -> skill | Extra condition (original) | Gameplay (status) | T358 changes |
|---|---|---|---|---|---|
| $80 | 0 | $24 -> $2F (06:85DE) | none | dodge on a double tap while running: profile 3, Y speed halved; AI uses it as "Dodge" (03:8EDF) next to a tackler (developer: **confirmed**, Germany and England dodge differently) | none |
| $40 | 1 | $19 -> $58 (06:8A58) | none | **jumping knee** at the ball carrier (B while running): sound $38, launch 9; AI: tackle order with the bit and the carrier close -> $19 (confirmed by the developer: Kunio, Horibata) | none |
| $20 | 2 | $32 -> $4C, $33/$34 -> $48 (06:8943, launch 3) | running jump (state $08); **also every player in wind** (`$05FC` >= 2, or 1 while running) | special volley in the air on a loose ball; working name **"Jump volley" (Удар в прыжке)**, chosen by Claude at the developer's request (move itself **hypothesis**; Sadzhi has it and no knee: developer) | wind grant removed (NOPs at A056); needs the one-shot flag `$0740+X` (set by 3D:`$6EE9`/08:`$BD45`, cleared at use); $32 -> $48, $34 -> $4C, $33 no longer; state $08 no longer checked |
| $10 | 3 | $41 -> $5C (06:8ADF) | keeper only ($41 is a keeper action) | **"Spinner" (Вертушка)**: keeper, a direction held + B, jumps forward and up spinning (developer) | also `$0785` = 1 (12:`$89A0` counts it down; `$73B3` reads it for a keeper in $5C) |
| $08 | 4 | $31/$22 -> $4A, $23 -> $51 (06:8930); $3B -> $50, $42 -> $4E (06:8959) | running (state $08) | **"Drill" (Сверло)**: B while running with a direction at the ball carrier, the player spins towards him (developer: Mexico) = $22 -> $4A; also slide $23 -> $51 and air attacks $3B -> $50, $42 -> $4E (variants **hypothesis**); AI without the bit uses $22 | drill **confirmed in T358** as described (developer). A03F keeps only $31 -> $4A and $42 -> $4E, so T358's drill comes from $31: the action-store hook 09:`$BD2B` (before `JMP $B712`) keeps a $31 only when `$7A40+X` != 0, else $11; the loose-ball B rule [$0B] is $07 instead of $31 (the only change of the rule tables). How B at the carrier becomes $31 (context, `$7A40`): not traced |
| $04 | 5 | $30 -> $57 (06:87DF) | holding the ball (state $40) | **jump with the ball** (launch $0A, sound $2B, angle = facing &#124; $40); **high jump** (developer: **confirmed**, Eritsune and whole teams; Germany and England have neither high jump nor knee) | none |
| $02 | 6 | $30/$52 -> $5B (06:8A40) | the ball is the other team's; `$5C` bit 6 clear; owner a field player or a keeper with `$0690` bit 7 | **"Krutyshka" (Крутышка)** (developer's name): jump at the carrier facing the attack (launch 4, sound $38), then the one-touch shot (ball movement 5); AI: tackle order with the bit and the carrier close -> $30 | owner check removed, `JSR $9B60` added; the handler gains `JSR $9EBF` (landing on another object) and loses the team facing (A00C), the shot is aimed by `$0776` instead (T358-SUPERS.md) |
| $01 | - | (not A03F) | set at half time by condition bit $40 (01:BCBA) | no slip: action 6 is skipped in weather `$0466` = 1 (ClassicActionTransition) | loader $16:`$9500` has no condition step (**not checked** whether T358 sets it elsewhere) |

## Not a skill: the shot from the ball (developer, 2026-12-18)
Every character can do it: stand on the ball, jump (A+B), then at once B (kick) or A (pass / pass-shot). It is a
general mechanic, not a bit of `$04F1`; the editor needs no flag for it.

## Who has what (T358 ids; roster values)

| Team (id) | Skills |
|---|---|
| Japan 1 (0) | Kunio $40, Eritsune $04, Sadzhi $20, Khoribata $40, Ivakabe $08, Geney (GK) $80+$10 |
| Japan 2 (1) | Ugadzhin $02, Onitake $80, Kumon $40, Kaydzuki $40, Tsuneo $80, Karlos (GK) $10+$02 |
| Italy (2) | all $10+$04 |
| Germany (3), England (10) | all $80 |
| Argentina (4) | all $80+$10 |
| Brazil (5), Cameroon (6) | all $04 |
| Mexico (7) | all $08 |
| Thailand (9) | all $40 |
| Guinea (11) | all $02 |
| Mongolia (8), Senegal (12), Korea (13) | none |

$10 works only for the keeper (slot 5): Geney, Karlos, Dzhovanni (Italy), Igita (Argentina).

## Open
- The $20 move is not seen on the machine (name is a working one).
- The drill's route in T358 (`$7A40`, context selection).
- T358's `$0740` conditions (3D:`$6EE9`, 08:`$BD45`, wind), `$9B60` in the $02 path, `$0785`.
